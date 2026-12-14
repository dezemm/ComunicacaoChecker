namespace ComunicacaoChecker;

internal sealed record MachineRequest(string Action, Guid? Adapter = null, bool Dns = false,
    string? Host = null, string[]? Protocols = null, Guid? ExpectedPoint = null)
{
    public string Title => Action switch
    {
        "express" => "Limpeza expressa", "restore" => "Restaurar configuração anterior",
        "public-dns" => "Alterar DNS", "resume" => "Concluir aplicação de DNS",
        "flush" => "Limpar cache DNS", "winsock" => "Redefinir Winsock", "ip" => "Redefinir TCP/IP",
        "tls" => "Configurar TLS/SSL · Schannel Client", "restart" => "Reiniciar Windows",
        _ => throw new InvalidDataException("Ação inválida.")
    };
}

internal sealed class Workflow(IOperationStore store, IMachine machine)
{
    public async Task Execute(MachineRequest request)
    {
        var state = store.Read();
        var item = new Operation(Guid.NewGuid(), DateTimeOffset.Now, request.Title, null, null, []);
        state.Operations.Add(item);
        void Add(Step step) { item.Steps.Add(step); store.Save(state); }
        store.Save(state);
        try
        {
            var boot = await machine.Boot();
            if (request.Action is "restore" or "resume" && state.Point != request.ExpectedPoint)
                throw new InvalidOperationException("O ponto atual mudou. Confira a configuração novamente.");
            if (request.Action == "restore")
            {
                var point = store.LoadPoint(state.Point) ?? throw new InvalidOperationException("Ponto salvo indisponível.");
                Add(new("Ponto de restauração", "Localizado", point.Describe()));
                if (point.RestoreIp || point.Tls.Length > 0)
                {
                    state = state with { RestartBoot = boot };
                    store.Save(state);
                }
                var ok = true;
                foreach (var adapter in point.Adapters)
                {
                    var result = await Capture($"Restaurar {adapter.Name}", () => machine.RestoreAdapter(adapter, point.RestoreIp));
                    Add(result);
                    ok &= result.Status == "Concluído";
                }
                foreach (var saved in point.Tls)
                {
                    var result = await Capture(saved.Protocol, () => Task.FromResult(RestoreTls(saved)));
                    Add(result);
                    ok &= result.Status == "Concluído";
                }
                if (ok) state = state with { Pending = null };
                Add(new("Verificação", ok ? "Concluído" : "Falha ou execução parcial",
                    ok ? "Os parâmetros salvos foram restaurados e verificados." : "Confira as falhas. O ponto permanece disponível."));
                return;
            }
            if (request.Action == "resume")
            {
                var pending = state.Pending ?? throw new InvalidOperationException("Nenhuma aplicação de DNS pendente.");
                if (boot == pending.Boot) throw new InvalidOperationException("Reinicie o Windows antes de aplicar o DNS.");
                var original = store.LoadPoint(state.Point) ?? throw new InvalidOperationException("Ponto original indisponível.");
                if (!original.Adapters.Any(a => a.Id == pending.Adapter && a.Families.Any(f => f.Name == "IPv4")))
                    throw new InvalidOperationException("O adaptador não consta do ponto original.");
                var result = await Capture("Aplicar DNS público", () => machine.PublicDns(pending.Adapter));
                if (result.Status == "Concluído") state = state with { Pending = null };
                Add(result);
                return;
            }
            if (state.Pending is not null && request.Action != "flush")
                throw new InvalidOperationException("Conclua o DNS pendente ou restaure a configuração anterior primeiro.");

            var protocols = request.Action == "express" ? WindowsMachine.Modern :
                request.Action == "tls" ? request.Protocols ?? [] : [];
            if (protocols.Any(protocol => !WindowsMachine.Protocols.Contains(protocol)) ||
                request.Action == "tls" && protocols.Length == 0)
                throw new InvalidOperationException("Seleção de protocolos inválida.");
            var tls = protocols.Where(machine.Supports).Distinct().Select(machine.ReadTls).ToArray();
            var restoreIp = request.Action is "express" or "ip";
            Adapter[] adapters = restoreIp || request.Action == "public-dns" ? await machine.Adapters() : [];
            adapters = adapters.Where(a => a.Families.Length != 0).ToArray();
            if (restoreIp && adapters.Length == 0)
                throw new InvalidOperationException("Nenhuma interface IP disponível para salvar antes do reset.");
            if (adapters.Select(a => a.Id).Distinct().Count() != adapters.Length || adapters.Any(a => a.Id == Guid.Empty))
                throw new InvalidOperationException("Identificadores de rede inválidos ou duplicados no ponto.");
            if (request.Action is "express" or "public-dns")
            {
                var selected = adapters.SingleOrDefault(a => a.Id == request.Adapter)
                    ?? throw new InvalidOperationException("O adaptador selecionado não foi localizado.");
                if ((request.Action == "public-dns" || request.Dns) && selected.Families.All(f => f.Name != "IPv4"))
                    throw new InvalidOperationException("O adaptador escolhido não tem configuração IPv4 disponível.");
                if (!restoreIp) adapters = [selected with { Families = selected.Families.Where(f => f.Name == "IPv4").ToArray() }];
                Add(new("Adaptador escolhido", "Identificado", selected.Describe()));
            }
            var pointToSave = new Point(Guid.NewGuid(), DateTimeOffset.Now, request.Title, restoreIp, adapters,
                tls.Where(t => !t.ExplicitlyEnabled).ToArray());
            store.SavePoint(pointToSave);
            if (pointToSave.Adapters.Length > 0 || pointToSave.Tls.Length > 0) state = state with { Point = pointToSave.Id };
            Add(new("Ponto de restauração", "Salvo", pointToSave.Describe()));

            if (request.Action == "express")
            {
                Add(await Capture("Firewall", () => machine.Firewall()));
                if (request.Host is { } host && Target.ValidHost(host) && !System.Net.IPAddress.TryParse(host, out _))
                    foreach (var server in new string?[] { null, "8.8.8.8", "1.1.1.1" })
                    {
                        var result = await Capture(server ?? "DNS atual", () => machine.Compare(host, server));
                        Add(server is null ? result with { Name = "DNS atual" } : result);
                    }
                else Add(new("Comparação de DNS", "Ignorada", "Nenhum nome de host foi selecionado."));
                await Reset("winsock");
                await Reset("ip");
                if (request.Dns)
                {
                    // A pilha TCP/IP foi redefinida nesta sessão. Identifique a
                    // interface pelo GUID no próximo boot antes de gravar DNS.
                    state = state with { Pending = new(request.Adapter!.Value, boot) };
                    Add(new("Aplicar DNS público", "Pendente", "Conclua a aplicação de DNS após reiniciar o Windows."));
                }
                else Add(new("Aplicar DNS público", "Ignorada", "Opção desmarcada."));
                Add(await Capture("Limpar cache DNS", () => machine.RunNetwork("flush")));
                ApplyTls();
            }
            else if (request.Action == "tls") ApplyTls();
            else if (request.Action == "public-dns")
                Add(await Capture("Aplicar DNS público", () => machine.PublicDns(request.Adapter!.Value)));
            else if (request.Action == "flush")
                Add(await Capture("Limpar cache DNS", () => machine.RunNetwork("flush")));
            else await Reset(request.Action);

            if (state.NeedsRestart(boot))
                Add(new("Reinicialização", "Pendente", "Use a opção Reiniciar Windows após salvar o trabalho."));

            async Task Reset(string action)
            {
                state = state with { RestartBoot = boot };
                store.Save(state);
                Add(await Capture(action == "ip" ? "Redefinir TCP/IP" : "Redefinir Winsock", () => machine.RunNetwork(action)));
            }

            void ApplyTls()
            {
                foreach (var protocol in protocols.Distinct())
                {
                    var before = tls.SingleOrDefault(t => t.Protocol == protocol);
                    if (before is null) { Add(new(protocol, "Sem suporte", "Indisponível no Schannel desta versão do Windows.")); continue; }
                    if (before.ExplicitlyEnabled) { Add(new(protocol, "Já habilitado", before.Describe(true), before.Entries())); continue; }
                    state = state with { RestartBoot = boot };
                    store.Save(state);
                    try
                    {
                        machine.EnableTls(protocol);
                        var after = machine.ReadTls(protocol);
                        Add(new(protocol, after.ExplicitlyEnabled ? "Concluído" : "Falha ou execução parcial",
                            $"{before.Describe(true)} → {after.Describe(true)}. Reabra o cliente. Reinicie o Windows se ele mantiver credenciais Schannel em uso.",
                            $"Antes\n{before.Entries()}\nDepois\n{after.Entries()}"));
                    }
                    catch (Exception ex)
                    {
                        var details = $"Antes\n{before.Entries()}";
                        try { details += $"\nDepois\n{machine.ReadTls(protocol).Entries()}"; } catch { }
                        Add(new(protocol, "Falha ou execução parcial", ex.Message, details));
                    }
                }
            }
        }
        catch (Exception ex) { Add(new("Operação", "Falha", ex.Message)); }
    }

    private Step RestoreTls(TlsState saved)
    {
        var before = machine.ReadTls(saved.Protocol);
        machine.RestoreTls(saved);
        var after = machine.ReadTls(saved.Protocol);
        var success = saved.Matches(after);
        return new(saved.Protocol, success ? "Concluído" : "Falha ou execução parcial",
            success ? "Chaves, tipos e valores originais verificados." : "O Registro diverge do ponto original. Confira os detalhes.",
            $"Antes\n{before.Entries()}\nDepois\n{after.Entries()}");
    }

    private static async Task<Step> Capture(string name, Func<Task<Step>> run)
    {
        try { return await run(); }
        catch (Exception ex) { return new(name, "Falha", ex.Message); }
    }
}
