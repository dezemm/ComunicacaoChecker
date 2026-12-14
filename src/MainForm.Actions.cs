using System.Text;

namespace ComunicacaoChecker;

internal sealed partial class MainForm
{
    private void AddFollowups(bool includeRetest = true)
    {
        if (includeRetest && state.Operations.LastOrDefault(o => o.TargetId is not null) is { TargetId: { } target } last)
            ButtonRow($"Retestar a última integração · {last.Title}", () => BeginTest(target, true), glyph: CheckerTheme.GlyphRefresh);
        if (state.Pending is { } pending)
        {
            if (boot.Length != 0 && boot != pending.Boot)
                ButtonRow("Concluir aplicação de DNS público", () =>
                {
                    if (!busy && Confirm("Aplicar 8.8.8.8 e 1.1.1.1 ao adaptador original?"))
                        BeginMachine(new("resume", ExpectedPoint: state.Point));
                }, true, glyph: CheckerTheme.GlyphShield);
            else Notice("DNS público aguardando a reinicialização do Windows.");
        }
        if (state.NeedsRestart(boot))
            ButtonRow("Reiniciar Windows", Restart, look: CheckerButton.Appearance.Warning, glyph: CheckerTheme.GlyphPower);
    }

    private void BuildNetwork()
    {
        // Ordem: pendências, adaptador, diagnóstico (somente leitura) e, por último, o bloco de manutenção que altera o Windows.
        AddFollowups(includeRetest: false);

        Subheading("Adaptador de rede");
        var selection = ChoiceField("Adaptador de rede");
        if (adapters is not null)
        {
            foreach (var adapter in adapters.Where(a => a.Families.Length > 0)
                .OrderByDescending(a => a.Status == "Up" && a.Families.Any(f => f.ActiveGateways.Length > 0))
                .ThenByDescending(a => a.Status == "Up").ThenBy(a => a.Name))
                selection.Items.Add(new AdapterChoice(adapter));
            if (selection.Items.Count != 0)
                selection.SelectedItem = selection.Items.Cast<AdapterChoice>().FirstOrDefault(a => a.Adapter.Id == selectedAdapter) ?? selection.Items[0];
        }
        Add(selection);
        var adapterStatus = new Label { AutoSize = true, ForeColor = Muted, Font = CheckerTheme.Caption };
        var networkDetails = Preview("");
        networkDetails.AccessibleName = "Dados técnicos do adaptador";
        networkDetails.Height = Px(150);
        networkDetails.Visible = false;
        var showNetwork = NewButton("Ver dados da rede");
        void UpdateAdapter()
        {
            if (selection.SelectedItem is AdapterChoice { Adapter: var adapter })
            {
                selectedAdapter = adapter.Id;
                var family = adapter.Families.FirstOrDefault(f => f.Name == "IPv4") ?? adapter.Families[0];
                adapterStatus.Text = $"{family.Name} · IP {(family.Dhcp ? "automático (DHCP)" : "manual")} · DNS {(family.DnsManual ? "manual" : "automático")}";
                adapterStatus.ForeColor = Muted;
                networkDetails.Text = adapter.Describe().ReplaceLineEndings(Environment.NewLine);
                showNetwork.Enabled = true;
                return;
            }
            adapterStatus.Text = adapterError is not null ? "Não foi possível consultar os adaptadores."
                : adapters is null ? "Consultando adaptadores…" : "Nenhum adaptador disponível.";
            adapterStatus.ForeColor = adapterError is null ? Muted : CheckerTheme.Error;
            networkDetails.Text = adapterError ?? "";
            showNetwork.Enabled = adapterError is not null;
        }
        showNetwork.Click += (_, _) =>
        {
            networkDetails.Visible = !networkDetails.Visible;
            showNetwork.Text = networkDetails.Visible ? "Ocultar dados da rede" : "Ver dados da rede";
            showNetwork.AccessibleName = showNetwork.Text;
            if (networkDetails.Visible) viewport.ScrollControlIntoView(networkDetails);
        };
        selection.SelectedIndexChanged += (_, _) => UpdateAdapter();
        UpdateAdapter();
        Add(adapterStatus);
        Toolbar(showNetwork, ActionButton("Atualizar adaptadores", () => { if (!busy) StartAdapterQuery(force: true); }));
        Add(networkDetails);

        Subheading("Diagnóstico e DNS", badge: "Somente leitura", badgeGlyph: CheckerTheme.GlyphView);
        Note("Consultas de leitura: não alteram a configuração da máquina.");
        var hosts = ChoiceField("Host para comparação DNS");
        hosts.Items.Add(new HostChoice("Selecione uma integração para comparar o DNS", null));
        var catalog = LoadCatalog();
        if (catalog is not null)
            foreach (var target in catalog.All.Where(t => t.Host is not null && Target.ValidHost(t.Host)))
                hosts.Items.Add(new HostChoice($"{target.Label} · {target.Host}", target));
        hosts.SelectedItem = hosts.Items.Cast<HostChoice>().FirstOrDefault(x => x.Target?.Id == selectedTarget?.Id) ?? hosts.Items[0];
        hosts.SelectedIndexChanged += (_, _) => selectedTarget = (hosts.SelectedItem as HostChoice)?.Target;
        Add(hosts);

        var reading = Grid(2,
        [
            ("Testar DNS público", CompareDns),
            ("Verificar firewall", () => BeginRead("Verificar firewall", async (add, token) => add(await machine.Firewall(token)), cancelable: true)),
            ("Teste de ping", () => Navigate(Page.Ping)),
            ("Tracert", () => OpenTrace(selectedTarget?.Id))
        ], 48);
        Opens(reading, "Teste de ping", "Tracert");

        // Zona de manutenção: identidade própria (cor de atenção + escudo), separada das consultas de leitura.
        var zoneTitle = Subheading("Manutenção da máquina", glyph: CheckerTheme.GlyphShield, badge: "Altera o Windows", maintenance: true);
        var zoneNote = Note("Estas ações alteram a configuração do Windows e podem pedir elevação (UAC).");
        zoneNote.ForeColor = CheckerTheme.MaintenanceNote;
        var express = ButtonRow("Limpeza expressa", Express, look: CheckerButton.Appearance.Maintenance, glyph: CheckerTheme.GlyphShield);
        express.Font = CheckerTheme.Strong;
        var restore = ButtonRow("Restaurar configuração anterior", Restore, look: CheckerButton.Appearance.Maintenance, glyph: CheckerTheme.GlyphShield);
        var restoreNote = Note("A restauração recupera as configurações salvas de rede e TLS. Cache DNS e Winsock ficam fora da restauração.");
        var maintenance = Grid(2,
        [
            ("Limpar cache DNS", () => BeginMachine(new("flush"))),
            ("Alterar DNS", AlterDns),
            ("Redefinir Winsock", () => { if (!busy && Confirm("Redefinir o catálogo Winsock? Será necessário reiniciar o Windows.")) BeginMachine(new("winsock")); }),
            ("Redefinir TCP/IP", () => { if (!busy && Confirm(ResetWarning)) BeginMachine(new("ip")); }),
            ("Configurar TLS/SSL", () => Navigate(Page.Tls))
        ], 48, CheckerButton.Appearance.Maintenance);
        foreach (var action in maintenance.Controls.OfType<CheckerButton>()) action.Glyph = CheckerTheme.GlyphShield;
        Opens(maintenance, "Configurar TLS/SSL");
        restoreNote.ForeColor = CheckerTheme.MaintenanceNote;
        MaintenanceZone(zoneTitle, zoneNote, express, restore, restoreNote, maintenance);
        if (adapters is null && adapterError is null) StartAdapterQuery();
    }

    private sealed record AdapterChoice(Adapter Adapter)
    {
        public override string ToString() => $"{Adapter.Name} · {Adapter.Status switch
        {
            "Up" => "Ativo", "Disconnected" => "Desconectado", "Disabled" => "Desabilitado", _ => "Indisponível"
        }}";
    }
    private sealed record HostChoice(string Text, Target? Target) { public override string ToString() => Text; }
    private const string ResetWarning = "O reset TCP/IP pode afetar vários adaptadores, o IP fixo e o acesso remoto. Será necessário reiniciar o Windows.";

    private void StartAdapterQuery(bool force = false)
    {
        if (adapterQuery is { IsCompleted: false }) return;
        if (force) { adapterError = null; adapters = null; }
        adapterQuery = Query();
        async Task Query()
        {
            await Task.Yield();
            try { adapters = await machine.Adapters(); adapterError = null; }
            catch (Exception ex) { adapterError = ex.Message; }
            if (!IsDisposed && page == Page.Network) Render(page);
        }
    }

    private Adapter? AdapterForAction()
    {
        var selected = adapters?.FirstOrDefault(a => a.Id == selectedAdapter);
        if (selected is null) ShowError("Selecione um adaptador de rede disponível.");
        return selected;
    }
    private void Express()
    {
        if (busy) return;
        var adapter = AdapterForAction();
        if (adapter is null) return;
        var host = selectedTarget?.Host;
        // O aviso de impacto fica fixo acima da área rolável; o plano vem antes dos dados técnicos do adaptador.
        var body = $"1. Salvar um ponto de restauração e consultar o firewall.\n2. Comparar DNS ({host ?? "nenhum host selecionado"}).\n" +
            "3. Redefinir Winsock e TCP/IP.\n4. Programar DNS público após reiniciar, se selecionado.\n" +
            "5. Limpar cache DNS.\n6. Verificar e habilitar TLS 1.2 e 1.3 suportados.\n7. Salvar o resultado.\n\n" +
            $"Adaptador selecionado\n{adapter.Describe()}";
        if (Review("Confirmar limpeza expressa", body, "Aplicar DNS público após reiniciar", out var applyDns, ResetWarning))
            BeginMachine(new("express", adapter.Id, applyDns, host));
    }
    private void AlterDns()
    {
        if (busy) return;
        var adapter = AdapterForAction();
        if (adapter is not null && Review("Confirmar alteração de DNS", adapter.Describe(), null, out _,
                "Aplicar DNS IPv4 manual 8.8.8.8 e 1.1.1.1 nesta ordem?"))
            BeginMachine(new("public-dns", adapter.Id));
    }
    private void Restore()
    {
        if (busy) return;
        try
        {
            var point = store.LoadPoint(state.Point);
            if (point is null) { ShowError("Nenhum ponto de restauração disponível."); return; }
            if (Review("Restaurar configuração anterior", point.Describe(), null, out _,
                "A restauração cobre os parâmetros de rede e TLS listados. O cache DNS e o catálogo Winsock ficam fora da restauração."))
                BeginMachine(new("restore", ExpectedPoint: point.Id));
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }
    private void CompareDns()
    {
        if (busy) return;
        var host = selectedTarget?.Host;
        if (host is null) { ShowError("Selecione uma integração com host cadastrado."); return; }
        BeginRead($"Comparar DNS · {selectedTarget!.Label}", async (add, token) =>
        {
            foreach (var server in new string?[] { null, "8.8.8.8", "1.1.1.1" })
            {
                var result = await machine.Compare(host, server, token);
                add(server is null ? result with { Name = "DNS atual" } : result);
                if (token.IsCancellationRequested) break;
            }
        }, cancelable: true);
    }
    private void Restart()
    {
        if (busy || !Confirm("Reiniciar o Windows agora? Salve o trabalho dos aplicativos abertos antes de continuar.")) return;
        BeginRead("Reiniciar Windows", async (add, _) =>
        {
            add(new("Solicitação", "Confirmada", "Solicitação de reinício do Windows registrada."));
            var result = await commands.Run(Commands.SystemExe("shutdown.exe"), ["/r", "/t", "0"], 6);
            add(new("Reinício", result.Ok ? "Solicitado" : "Falha",
                result.Ok ? "O Windows recebeu a solicitação de reinício." : "O Windows recusou a solicitação.", result.Details));
        });
    }
    private void BuildTls()
    {
        Heading($"Windows {Environment.OSVersion.Version} · Schannel Client");
        Note("As alterações se aplicam aos clientes que usam Schannel. Reabra o aplicativo que usa a conexão após alterar o perfil Client.");
        var legacy = new List<CheckBox>();
        // Mesma consulta e mesma ordem de leitura; só o agrupamento visual muda (modernos, depois legados).
        var labels = new Dictionary<string, (string Text, bool Supported)>();
        foreach (var protocol in WindowsMachine.Protocols)
        {
            var supported = machine.Supports(protocol);
            string label;
            try { label = $"{protocol} — {machine.ReadTls(protocol).Describe(supported)}"; }
            catch (Exception ex) { label = $"{protocol} — Erro de consulta: {ex.Message}"; }
            labels[protocol] = (label, supported);
        }
        Subheading("Protocolos modernos");
        foreach (var protocol in WindowsMachine.Protocols.Where(p => !WindowsMachine.Legacy.Contains(p)))
            Add(new Label { Text = labels[protocol].Text, AutoSize = true, Font = CheckerTheme.Strong, ForeColor = Ink });
        ButtonRow("Habilitar TLS 1.2 e 1.3", () =>
        {
            if (!busy && Confirm("Habilitar TLS 1.2 e TLS 1.3 quando suportados, no perfil Client do Schannel?"))
                BeginMachine(new("tls", Protocols: WindowsMachine.Modern));
        }, look: CheckerButton.Appearance.Maintenance, glyph: CheckerTheme.GlyphShield);
        Subheading("Protocolos legados");
        Note("Marque somente o que a integração exige. Protocolos sem suporte neste Windows ficam desabilitados.");
        foreach (var protocol in WindowsMachine.Protocols.Where(p => WindowsMachine.Legacy.Contains(p)))
        {
            var (label, supported) = labels[protocol];
            var check = new CheckBox { Text = label, Tag = protocol, AutoSize = true, Enabled = supported, Checked = false,
                Padding = new Padding(Px(6), Px(2), 0, Px(2)), ForeColor = supported ? Ink : Muted };
            legacy.Add(check);
            Add(check);
        }
        var legacyButton = ButtonRow("Compatibilidade legada", () =>
        {
            if (busy) return;
            var chosen = legacy.Where(box => box.Enabled && box.Checked).Select(box => (string)box.Tag!).ToArray();
            if (chosen.Length == 0) { ShowError("Marque pelo menos um protocolo legado com suporte."); return; }
            if (Confirm($"Habilitar os seguintes protocolos legados no perfil Client do Schannel?\n\n{string.Join("\n", chosen)}"))
                BeginMachine(new("tls", Protocols: chosen));
        }, look: CheckerButton.Appearance.Maintenance, glyph: CheckerTheme.GlyphShield);
    }

    private async void BeginMachine(MachineRequest request)
    {
        if (busy) return;
        SetBusy(true, request.Title + "…");
        Navigate(Page.Results);
        workerRunning = true;
        try
        {
            var error = await Program.Elevated(request, store);
            RefreshState();
            if (error is not null)
            {
                var item = StartOperation(request.Title);
                StepAdd(item, new("Execução administrativa", "Falha", error));
            }
        }
        catch (Exception ex) { ShowError(ex.Message); }
        finally
        {
            workerRunning = false;
            adapters = null;
            adapterError = null;
            SetBusy(false);
            if (page is Page.Home or Page.Network or Page.Results) Render(page);
        }
    }
    private async void BeginRead(string title, Func<Action<Step>, CancellationToken, Task> run, bool cancelable = false)
    {
        if (busy) return;
        try
        {
            var item = StartOperation(title);
            using var source = cancelable ? new CancellationTokenSource() : null;
            cancellation = source;
            SetBusy(true, title + "…");
            Navigate(Page.Results);
            try { await run(step => StepAdd(item, step), source?.Token ?? default); }
            catch (OperationCanceledException) when (source?.IsCancellationRequested == true)
            {
                StepAdd(item, new("Operação", "Cancelado", "Teste interrompido pelo usuário."));
            }
            catch (Exception ex) { StepAdd(item, new("Operação", "Falha", ex.Message)); }
            finally { cancellation = null; SetBusy(false); }
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    /// <summary>
    /// Revisão antes de uma alteração administrativa. Ordem fixa, de cima para baixo: título, aviso de impacto
    /// (fora da rolagem), detalhes roláveis, opção e botões. O aviso fica visível antes de "Confirmar" em qualquer tamanho.
    /// </summary>
    /// <summary>
    /// Revisão antes de uma alteração administrativa. Ordem fixa, de cima para baixo: título com escudo, aviso de impacto
    /// (fora da rolagem), detalhes roláveis, opção e faixa de botões. O aviso fica visível antes de "Confirmar" em qualquer tamanho.
    /// </summary>
    private bool Review(string title, string text, string? choice, out bool selected, string? warning = null)
    {
        using var dialog = DialogShell(title, Math.Min(Px(670), Width - Px(12)), Math.Min(Px(525), Height - Px(12)));
        var outer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty, BackColor = CheckerTheme.Surface };
        outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = Padding.Empty,
            Padding = new Padding(Px(20), Px(18), Px(20), Px(14)), BackColor = CheckerTheme.Surface };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(DialogTitle(title), 0, 0);
        if (warning is not null)
            layout.Controls.Add(new NoticeLabel { Text = warning, Dock = DockStyle.Fill, AutoSize = true, Font = CheckerTheme.Strong,
                BackColor = CheckerTheme.WarningFill, ForeColor = CheckerTheme.Warning,
                Margin = new Padding(0, 0, 0, Px(12)), Padding = new Padding(Px(42), Px(10), Px(14), Px(10)) }, 0, 1);
        var preview = Preview(text, technical: false);
        preview.BorderStyle = BorderStyle.None;
        preview.BackColor = CheckerTheme.SurfaceAlt;
        preview.Dock = DockStyle.Fill;
        preview.Margin = Padding.Empty;
        preview.AccessibleName = "Detalhes da ação";
        layout.Controls.Add(new FrameHost(preview, CheckerTheme.Line) { Dock = DockStyle.Fill, Margin = Padding.Empty }, 0, 2);
        var option = new CheckBox { Text = choice ?? "", AutoSize = true, Visible = choice is not null,
            Margin = new Padding(0, Px(10), 0, 0), BackColor = CheckerTheme.Surface };
        layout.Controls.Add(option, 0, 3);
        outer.Controls.Add(layout, 0, 0);
        var (actions, _, no) = DialogActions("Confirmar", "Cancelar");
        outer.Controls.Add(actions, 0, 1);
        dialog.Controls.Add(outer);
        dialog.CancelButton = no;
        dialog.ActiveControl = no;
        var result = dialog.ShowDialog(this) == DialogResult.OK;
        selected = option.Checked;
        return result;
    }

    /// <summary>Título de diálogo: bloco com escudo na cor de manutenção + texto.</summary>
    private Label DialogTitle(string title) => new SectionLabel
    {
        Text = title, Dock = DockStyle.Fill, Font = CheckerTheme.Section, ForeColor = Ink,
        Glyph = CheckerTheme.GlyphShield, GlyphColor = CheckerTheme.MaintenanceStripe, Margin = new Padding(0, 0, 0, Px(12))
    };

    /// <summary>Pergunta sim/não no padrão visual do aplicativo; a opção segura recebe o foco e responde ao Esc.</summary>
    private bool AskDialog(string title, string message, string yesText, string noText)
    {
        // Tamanho calculado pelo texto: largura fixa e altura suficiente para a mensagem inteira, sem rolagem.
        var clientWidth = Math.Min(Px(460), Math.Max(Px(300), Width - Px(40)));
        var notice = new NoticeLabel { Text = message, Dock = DockStyle.Fill, Font = CheckerTheme.Body,
            BackColor = CheckerTheme.WarningFill, ForeColor = CheckerTheme.Warning,
            Margin = Padding.Empty, Padding = new Padding(Px(42), Px(12), Px(14), Px(12)) };
        var textWidth = clientWidth - Px(40) - notice.Padding.Horizontal;
        var textHeight = TextRenderer.MeasureText(message, CheckerTheme.Body, new Size(textWidth, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        using var dialog = DialogShell(title, clientWidth, 0);
        dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
        dialog.ClientSize = new Size(clientWidth, Px(20 + 18) + textHeight + notice.Padding.Vertical + Px(CheckerTheme.ControlHeight + 4 + 24 + 1));
        var outer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty, BackColor = CheckerTheme.Surface };
        outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var body = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(Px(20), Px(20), Px(20), Px(18)),
            BackColor = CheckerTheme.Surface };
        body.Controls.Add(notice);
        outer.Controls.Add(body, 0, 0);
        var (actions, _, no) = DialogActions(yesText, noText);
        outer.Controls.Add(actions, 0, 1);
        dialog.Controls.Add(outer);
        dialog.CancelButton = no;
        dialog.ActiveControl = no;
        return dialog.ShowDialog(this) == DialogResult.OK;
    }

    private Form DialogShell(string title, int width, int height)
    {
        var dialog = new Form
        {
            Text = title, Font = Font, StartPosition = FormStartPosition.CenterParent, AutoScaleMode = AutoScaleMode.Dpi,
            ShowInTaskbar = false, BackColor = CheckerTheme.Surface, ForeColor = Ink, Icon = Icon, MinimizeBox = false, MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.Sizable, Size = new Size(width, Math.Max(height, Px(160))), KeyPreview = true
        };
        dialog.HandleCreated += (_, _) => CheckerTheme.ApplyTitleBar(dialog);
        return dialog;
    }

    private (FlowLayoutPanel Row, CheckerButton Yes, CheckerButton No) DialogActions(string yesText, string noText)
    {
        // Faixa de ações: fundo neutro, linha superior e botões à direita (confirmação na cor de manutenção, depois Cancelar/Não).
        var actions = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = Padding.Empty,
            Padding = new Padding(Px(16), Px(12), Px(14), Px(12)), BackColor = CheckerTheme.SurfaceAlt };
        actions.Paint += (_, e) => CheckerTheme.Fill(e.Graphics, new Rectangle(0, 0, actions.Width, 1), CheckerTheme.Line);
        var yes = NewButton(yesText, look: CheckerButton.Appearance.MaintenanceSolid);
        yes.Backdrop = CheckerTheme.SurfaceAlt;
        yes.DialogResult = DialogResult.OK;
        yes.TabIndex = 0;
        var no = NewButton(noText);
        no.Backdrop = CheckerTheme.SurfaceAlt;
        no.DialogResult = DialogResult.Cancel;
        no.TabIndex = 1;
        no.Margin = Padding.Empty;
        actions.Controls.AddRange([no, yes]);
        return (actions, yes, no);
    }
}
