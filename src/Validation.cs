using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace ComunicacaoChecker;

internal static class Validation
{
    public static int Run(string output, Commands commands, Diagnostics diagnostics, WindowsMachine machine)
    {
        var temporary = Path.Combine(Path.GetTempPath(), $"ComunicacaoChecker-validacao-{Guid.NewGuid():N}");
        var rows = new List<string>();
        var failures = 0;
        void Check(string name, Action action)
        {
            try { action(); rows.Add($"PASSOU · {name}"); }
            catch (Exception ex) { failures++; rows.Add($"FALHOU · {name}\n{ex}"); }
        }
        var stateStore = new Store(temporary);
        try
        {
            Check("Catálogo, 27 UFs, 19 SVRS, endereços e validação de entradas", () =>
            {
                var catalog = Catalog.Load(Program.CatalogPath);
                Require(catalog.Sefaz.Length == 27 && catalog.Sefaz.Count(t => t.Autorizador == "SVRS") == 19);
                Require(catalog.Sefaz.Single(t => t.Id == "DF").Autorizador == "SVRS");
                Require(catalog.Sefaz.Where(t => t.Autorizador != "SVRS").Select(t => t.Id).Order().SequenceEqual("AM GO MG MS MT PR RS SP".Split(' ')));
                Require(catalog.Sefaz.All(t => t.Porta == 443 && t.Configured));
                Require(catalog.SefazNfe.Length == 27 && catalog.SefazNfe.All(t => t.Porta == 443 && t.Configured && t.Label.StartsWith("NF-e")));
                Require(catalog.Sefaz.Single(t => t.Id == "DF").Label.StartsWith("NFC-e"));
                Require(catalog.SefazNfe.Where(t => t.Autorizador == "SVRS").Select(t => t.Uf).Order()
                    .SequenceEqual("AC AL AP CE DF ES PA PB PI RJ RN RO RR SC SE TO".Split(' ')));
                Require(catalog.SefazNfe.Single(t => t.Autorizador == "SVAN").Uf == "MA");
                Require(catalog.SefazNfe.Where(t => t.Uf == t.Autorizador).Select(t => t.Uf).Order()
                    .SequenceEqual("AM BA GO MG MS MT PE PR RS SP".Split(' ')));
                Require(catalog.SefazNfe.Select(t => t.Host).Distinct().Count() == 12);
                Require(catalog.FarmaciaPopular.Length == 2 && catalog.FarmaciaPopular.All(t => t.Url!.EndsWith("?wsdl")));
                Require(catalog.Integracoes.Single(t => t.Id == "funcional").Host == "www.funcionalcard.com.br");
                Require(catalog.Integracoes.Single(t => t.Id == "ifood").Host == "merchant-api.ifood.com.br");
                var license = catalog.Integracoes.Single(t => t.Id == "licenca-big");
                Require(license is { Nome: "Licença Sistema BIG", Host: "api.linx.com.br", Porta: 443, Url: "https://api.linx.com.br/app-licensing" });
                Require(catalog.All.Single(t => t.Id == "dermaclub").Url == "https://gateway.zicardapi.com.br/trackingsales/v03/autorizador/");
                var epharma = catalog.Integracoes.Single(t => t.Id == "epharma");
                Require(epharma is { Nome: "Epharma", Host: "api.epharma.com.br", Porta: 443, Url: "https://api.epharma.com.br/" });
                epharma.Validate();
                var farmaciasApp = catalog.Integracoes.Single(t => t.Id == "farmacias-app");
                Require(farmaciasApp is { Nome: "Farmacias APP", Host: "api.farmaciasapp.com.br", Porta: 443,
                    Url: "https://api.farmaciasapp.com.br" });
                farmaciasApp.Validate();
                Require(catalog.All.Single(t => t.Id == "equals").Url == "https://ws-conciliacao.linxsaas.com.br/ws_RelatoriosConciliacao.asmx?WSDL");
                Require(catalog.All.Single(t => t.Id == "sngpc").Url == "https://sngpc.anvisa.gov.br/webservice/sngpc.asmx");
                var bigReports = catalog.Retaguarda.Single(t => t.Id == "relatorios-big");
                Require(bigReports is { Host: "relatorios.bigsistemas.com.br", Porta: 80,
                    Url: "http://relatorios.bigsistemas.com.br/wsrelatorios.asmx" });
                bigReports.Validate();
                var plugPharma = catalog.Retaguarda.Single(t => t.Id == "plugpharma");
                Require(plugPharma is { Host: "plug.linxfarma.com", Porta: 8080,
                    Url: "http://plug.linxfarma.com:8080/palas.server.webservice.transmissao/TransmissaoWS?wsdl" });
                plugPharma.Validate();
                var big = PartnerCatalog.Fidelity.Select(web: false).ToArray();
                var web = PartnerCatalog.Fidelity.Select(web: true).ToArray();
                Require(big.Length == 85 && web.Length == 85 && big.All(t => t.Porta == 80) && web.All(t => t.Porta == 80));
                Require(big.Select(t => t.Id[PartnerCatalog.Fidelity.BigPrefix.Length..])
                    .SequenceEqual(web.Select(t => t.Id[PartnerCatalog.Fidelity.WebPrefix.Length..])));
                var agreementBig = PartnerCatalog.Agreement.Select(web: false).ToArray();
                var agreementWeb = PartnerCatalog.Agreement.Select(web: true).ToArray();
                Require(agreementBig.Length == 36 && agreementWeb.Length == 36);
                Require(agreementBig.Select(t => t.Id[PartnerCatalog.Agreement.BigPrefix.Length..])
                    .SequenceEqual(agreementWeb.Select(t => t.Id[PartnerCatalog.Agreement.WebPrefix.Length..])));
                Require(agreementBig.Single(t => t.Host == "177.39.144.50").Url == "http://177.39.144.50/wpegaautor/");
                Require(agreementWeb.Single(t => t.Host == "177.39.144.50").Url == "http://177.39.144.50/webestabelecimentos/");
                Require(agreementBig.Single(t => t.Host == "farmazul.ddns.net").Porta == 8081);
                Require(agreementWeb.Single(t => t.Host == "hipersete.ddns-intelbras.com.br").Porta == 18080);
                Require(agreementWeb.Single(t => t.Id == "convenio-web-azfarma").Url ==
                    "http://azfarma.bigconecta.com.br/estabelecimentos/");
                Require(agreementWeb.Single(t => t.Id == "convenio-web-azfarma").Label.StartsWith("Convênio · WEB"));
                Require(catalog.All.Select(t => t.Id).Distinct(StringComparer.Ordinal).Count() == catalog.All.Count());
                var trn = catalog.All.Where(t => t.Id.StartsWith(Catalog.TrnTerminalPrefix, StringComparison.Ordinal)).ToArray();
                Require(trn.Length == 25 && trn.All(t => t.Configured && t.Url is null));
                foreach (var server in new[] { "stc0201", "stc0202", "stc0301", "stc0302", "stc0000" })
                    Require(trn.Where(t => t.Host == $"{server}.trncentre.com.br").Select(t => t.Porta!.Value)
                        .SequenceEqual(Enumerable.Range(server == "stc0000" ? 6002 : 5002, 5)));
                Require(catalog.All.Single(t => t.Id == "fidelidade-big-agafarma").Url ==
                    "http://agafarma.bigconecta.com.br/wpegaautor/wsconvenio.asmx");
                Require(catalog.All.Single(t => t.Id == "fidelidade-web-agafarma").Url ==
                    "http://agafarma.bigconecta.com.br/estabelecimentos/");
                Require(catalog.All.Single(t => t.Id == "fidelidade-web-amadeusmais").Url ==
                    "http://amadeusmais.ddns.net/webestabelecimentos/");
                Require(catalog.All.Single(t => t.Id == "fidelidade-big-redermfarma").Url ==
                    "http://redermfarma.bigconecta.com.br/wpegaautor/");
                Require(web.Count(t => t.Url!.EndsWith("/estabelecimentos/")) == 5);
                Require(catalog.Retaguarda.Single(t => t.Id == "dome-linx") is
                    { Host: "dome.linx.com.br", Porta: 443, Url: "https://dome.linx.com.br/integracao/api/" });
                Require(catalog.Retaguarda.Single(t => t.Id == "dome-azure") is
                    { Host: "domeapi-prod.azurewebsites.net", Porta: 443, Url: "https://domeapi-prod.azurewebsites.net/api/" });
                Require(catalog.RetaguardaFor("dome").Count() == 2);
                var imendes = catalog.RetaguardaFor("imendes").ToArray();
                Require(imendes.All(t => t.Host == "consultatributos.com.br" && t.Porta == 8080));
                Require(imendes.Select(t => t.Url).SequenceEqual(new[] { "GetStatusCliente/", "Federal", "EstadualConfigTrib", "EnviaRecebeDados" }
                    .Select(route => "http://consultatributos.com.br:8080/api/v1/public/" + route)));
                Directory.CreateDirectory(temporary);
                var legacyPath = Path.Combine(temporary, "catalogo-anterior.json");
                var tef = catalog.Integracoes.Single(t => t.Id == "tef");
                Require(tef is { Host: "tef-stlb01.linxsaas.com.br", Porta: 7800, Url: null });
                var configuredTef = tef with { Host = "192.0.2.1", Porta = 443 };
                var legacy = new
                {
                    Integracoes = catalog.Integracoes.Where(t => t.Id is not ("dermaclub" or "epharma" or "farmacias-app" or "licenca-big" or "tef"))
                        .Append(configuredTef).ToArray(),
                    catalog.Sefaz,
                    catalog.FarmaciaPopular
                };
                File.WriteAllText(legacyPath, JsonSerializer.Serialize(legacy, Store.Json));
                var upgraded = Catalog.Load(legacyPath);
                Require(upgraded.All.Single(t => t.Id == "licenca-big") == license);
                Require(upgraded.All.Single(t => t.Id == "tef") == configuredTef);
                Require(upgraded.All.Single(t => t.Id == "dermaclub") == catalog.All.Single(t => t.Id == "dermaclub"));
                Require(upgraded.Integracoes.Single(t => t.Id == "epharma") == epharma);
                Require(upgraded.Integracoes.Single(t => t.Id == "farmacias-app") == farmaciasApp);
                Require(upgraded.Retaguarda.SequenceEqual(catalog.Retaguarda));
                Require(upgraded.SefazNfe.SequenceEqual(catalog.SefazNfe));
                var customizedDome = catalog.RetaguardaFor("dome").First() with { Nome = "DOME da loja" };
                var previousRetaguarda = catalog with
                {
                    Retaguarda = [customizedDome, ..catalog.RetaguardaFor("dome").Skip(1)]
                };
                File.WriteAllText(legacyPath, JsonSerializer.Serialize(previousRetaguarda, Store.Json));
                var migrated = Catalog.Load(legacyPath);
                Require(migrated.RetaguardaFor("dome").First() == customizedDome);
                Require(migrated.RetaguardaFor("imendes").SequenceEqual(imendes));
                Require(migrated.Retaguarda.Single(t => t.Id == "relatorios-big") == bigReports);
                Require(migrated.Retaguarda.Single(t => t.Id == "plugpharma") == plugPharma);
                var blankTef = tef with { Host = null, Porta = null };
                var oldCatalog = catalog with { Integracoes = [..catalog.Integracoes.Where(t => t.Id != "tef"), blankTef] };
                File.WriteAllText(legacyPath, JsonSerializer.Serialize(oldCatalog, Store.Json));
                Require(Catalog.Load(legacyPath).All.Single(t => t.Id == "tef") == tef);
                foreach (var target in catalog.All) target.Validate();
                var qr = catalog.Integracoes.First();
                foreach (var invalid in new[]
                {
                    qr with { Host = "host;Get-Process" }, qr with { Porta = 65536 },
                    qr with { Url = "https://nome:senha@api.linxpayhub.com.br/" }, qr with { Url = "https://outro.example/" },
                    qr with { Url = qr.Url + "?token=privado" },
                    qr with { Url = "http://api.linxpayhub.com.br:443/" },
                    imendes[0] with { Url = "http://usuario:senha@consultatributos.com.br:8080/api/v1/public/GetStatusCliente/" }
                })
                {
                    try { invalid.Validate(); }
                    catch (InvalidDataException) { continue; }
                    throw new InvalidDataException("Um destino inválido foi aceito.");
                }
            });
            Check("DNS e TCP em localhost, TEF e TRN CENTRE sem etapa HTTPS", () =>
            {
                var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                try
                {
                    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
                    var results = new List<Step>();
                    diagnostics.Test(new("local", "Loopback", "127.0.0.1", port, null, null, null), results.Add, default).GetAwaiter().GetResult();
                    Require(results.Select(s => s.Status).SequenceEqual(new[] { "Não se aplica", "Concluído", "Não se aplica" }),
                        string.Join(" | ", results.Select(s => s.Summary + " " + s.Details)));
                    var legacyTef = JsonSerializer.Deserialize<Target>(
                        $$"""{"id":"tef","nome":"TEF local","host":"127.0.0.1","porta":{{port}},"tls":true}""", Store.Json)!;
                    var tefResults = new List<Step>();
                    diagnostics.Test(legacyTef, tefResults.Add, default).GetAwaiter().GetResult();
                    Require(tefResults.Select(s => s.Name).SequenceEqual(new[] { "DNS", "TCP" }));
                    Require(tefResults[1].Status == "Concluído");
                    var trnResults = new List<Step>();
                    var terminal = Catalog.TrnTerminals[0] with { Host = "127.0.0.1", Porta = port };
                    diagnostics.Test(terminal, trnResults.Add, default).GetAwaiter().GetResult();
                    Require(trnResults.Select(s => s.Name).SequenceEqual(new[] { "DNS", "TCP" }));
                    Require(trnResults[1].Status == "Concluído");
                    var dns = diagnostics.Dns("localhost", null).GetAwaiter().GetResult();
                    Require(dns.Status == "Concluído" && dns.Summary.Contains("127.0.0.1"), dns.Summary);
                }
                finally { listener.Stop(); }
                Require(Diagnostics.Tcp(new(0, "TcpTestSucceeded=False", "")).Status == "Falha de TCP");
                Require(Diagnostics.Tcp(new(0, "incompleto", "")).Status == "Inconclusivo");
            });
            Check("Ping manual e tracert em loopback, saltos sem resposta e análise de latência", () =>
            {
                Require(Diagnostics.PingHost("https://localhost:123/caminho") == "localhost");
                Require(Diagnostics.PingHost("https://login:senha@localhost/") is null);
                Require(Diagnostics.PingHost("-t") is null);
                var events = new List<Step>();
                diagnostics.ManualPing("127.0.0.1", events.Add, default).GetAwaiter().GetResult();
                Require(events.Last() is { Name: "Ping", Status: "Concluído" } && events.Last().Summary.Contains("4/4"));
                events.Clear();
                diagnostics.TraceRoute("127.0.0.1", events.Add, default).GetAwaiter().GetResult();
                Require(events.Any(step => step is { Name: "Tracert", Status: "Concluído" }),
                    string.Join("\n", events.Select(step => $"{step.Name}: {step.Summary}\n{step.Details}")));
                var destination = IPAddress.Parse("192.0.2.5");
                var gateway = IPAddress.Parse("192.0.2.1");
                var measured = Diagnostics.ReadTrace("""
                    1  <1 ms  <1 ms  <1 ms  192.0.2.1
                    2  70 ms  73 ms  74 ms  192.0.2.2
                    3  *  *  *  Esgotado o tempo limite do pedido.
                    4  5 ms  6 ms  7 ms  192.0.2.4
                    5  65 ms  66 ms  67 ms  192.0.2.5
                    """);
                Require(measured.Count == 5 && measured[2].Rtt is null);
                Require(Diagnostics.AnalyzeTrace(measured, destination, gateway, 0, 0).Summary.Contains("próximo ao servidor"));
                Require(Diagnostics.AnalyzeTrace(measured.Take(4).ToArray(), destination, gateway, 0, 0).Status == "Inconclusivo");
                Require(Diagnostics.AnalyzeTrace(measured, destination, gateway, 12, 0).Summary.Contains("máquina local"));
                var gatewaySlow = new[] { new Diagnostics.Hop(1, gateway, 25), new Diagnostics.Hop(2, destination, 30) };
                Require(Diagnostics.AnalyzeTrace(gatewaySlow, destination, gateway, 0, 25).Summary.Contains("roteador local"));
            });
            Check("HTTP 404, TLS, cert. de cliente, tempo, censura e cancelamento", () =>
            {
                var http = Diagnostics.WebResponse(new(0, "CC_HTTP=404;0.023\n",
                    "* SSL connection using TLSv1.3 / secret\n> GET /codigo-privado HTTP/1.1\n< HTTP/1.1 404 custom\n< Set-Cookie: cookieprivado\n< X-Transaction: transacaoprivada"));
                Require(http.Status == "Resposta HTTP" && http.Summary.Contains("404") && http.Summary.Contains("TLSv1.3") && http.Summary.Contains("0,023"));
                Require(!http.Details.Contains("privad") && !http.Details.Contains("secret") && !http.Details.Contains("custom"));
                Require(Diagnostics.WebResponse(new(60, "CC_HTTP=000;0.2", "curl: (60) certificate verify failed")).Status == "Falha de TLS");
                Require(Diagnostics.WebResponse(new(58, "", "* schannel: disabled automatic use of client certificate")).Summary.Contains("exigiu") == false);
                Require(Diagnostics.WebResponse(new(35, "", "* TLS alert certificate required")).Summary.Contains("exigiu"));
                Require(Diagnostics.WebResponse(new(28, "CC_HTTP=000;1.2", "")).Status == "Tempo esgotado");
                Require(Diagnostics.WebResponse(new(0, "CC_HTTP=405;0.2", "< HTTP/1.1 405"), secure: false)
                    is { Name: "HTTP", Status: "Resposta HTTP" });
                using var cancel = new CancellationTokenSource();
                cancel.Cancel();
                var error = commands.Run(Commands.SystemExe("curl.exe"), ["--version"], 2, cancel.Token).GetAwaiter().GetResult();
                Require(error.Interrupted == "Cancelado");
                Require(commands.Run(Commands.SystemExe("comando-inexistente-checker.exe"), [], 2).GetAwaiter().GetResult().Interrupted == "Comando indisponível");
            });
            Check("GET sem corpo por HTTP em loopback, com resultado identificado como HTTP", () =>
            {
                var listener = new TcpListener(IPAddress.Loopback, 0);
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                listener.Start();
                var request = ReceiveRequest();
                try
                {
                    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
                    var events = new List<Step>();
                    diagnostics.Test(new("imendes-local", "HTTP local", "127.0.0.1", port,
                        $"http://127.0.0.1:{port}/api/v1/public/Federal", null, null), events.Add, timeout.Token).GetAwaiter().GetResult();
                    Require(request.GetAwaiter().GetResult() == "GET /api/v1/public/Federal HTTP/1.1");
                    Require(events.Select(s => s.Name).SequenceEqual(new[] { "DNS", "TCP", "HTTP" }));
                    Require(events[^1] is { Status: "Resposta HTTP" } && events[^1].Summary.Contains("200"));
                }
                finally { timeout.Cancel(); listener.Stop(); }

                async Task<string> ReceiveRequest()
                {
                    while (true)
                    {
                        using var client = await listener.AcceptTcpClientAsync(timeout.Token);
                        using var stream = client.GetStream();
                        using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                        var line = await reader.ReadLineAsync(timeout.Token);
                        if (line is null) continue;
                        while (await reader.ReadLineAsync(timeout.Token) is { Length: > 0 }) { }
                        await stream.WriteAsync("HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray(), timeout.Token);
                        return line;
                    }
                }
            });
            Check("Falha HTTPS em loopback dispara somente DNS e TCP do host", () =>
            {
                var listener = new TcpListener(IPAddress.Loopback, 0);
                using var stop = new CancellationTokenSource();
                listener.Start();
                var worker = Task.Run(async () =>
                {
                    while (!stop.IsCancellationRequested)
                    {
                        using var client = await listener.AcceptTcpClientAsync(stop.Token);
                    }
                });
                try
                {
                    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
                    var events = new List<Step>();
                    diagnostics.Test(new("local", "Loopback", "127.0.0.1", port, $"https://127.0.0.1:{port}/", null, null),
                        events.Add, default).GetAwaiter().GetResult();
                    Require(events.Select(s => s.Name).SequenceEqual(new[] { "DNS", "TCP", "HTTPS", "Reteste do host",
                        "DNS (somente host)", "TCP (somente host)" }), string.Join(", ", events.Select(s => s.Name)));
                    Require(events[1].Status == "Concluído" && events[^1].Status == "Concluído");
                }
                finally
                {
                    stop.Cancel();
                    try { worker.GetAwaiter().GetResult(); } catch (OperationCanceledException) { }
                    listener.Stop();
                }
            });
            Check("Windows real em leitura: boot, adaptadores, Schannel e firewall", () =>
            {
                Require(machine.Boot().GetAwaiter().GetResult().Length > 10);
                var adapters = machine.Adapters().GetAwaiter().GetResult();
                Require(adapters.Length > 0 && adapters.Any(a => a.Families.Length > 0));
                var adapterId = adapters.First(a => a.Families.Length > 0).Id;
                Require(machine.QueryAdapters(adapterId).GetAwaiter().GetResult().Single().Id == adapterId,
                    "Falha ao localizar um adaptador pelo identificador estável usado na restauração.");
                Require(machine.ReadTls("TLS 1.2").Protocol == "TLS 1.2");
                var firewall = machine.Firewall().GetAwaiter().GetResult();
                Require(firewall.Status == "Concluído", firewall.Details);
            });
            Check("Expressa simulada, erro parcial, reinício, reteste e restauração persistente", () =>
            {
                var fake = new SimulatedMachine();
                var workflow = new Workflow(stateStore, fake);
                workflow.Execute(new("express", fake.Adapter.Id, true, "localhost")).GetAwaiter().GetResult();
                var restartedStore = new Store(temporary);
                var before = restartedStore.Read();
                var original = restartedStore.LoadPoint(before.Point)!;
                Require(before.Point is not null && before.Pending is not null && before.NeedsRestart(fake.CurrentBoot));
                Require(original.RestoreIp && original.Adapters.Single().Families.Single() is { Dhcp: false, DnsManual: false });
                Require(original.Tls.Single().Enabled?.Kind == Microsoft.Win32.RegistryValueKind.String);
                Require(fake.Events.SequenceEqual(new[] { "snapshot", "firewall", "dns-atual", "8.8.8.8", "1.1.1.1", "winsock", "ip", "flush", "enable TLS 1.2" }),
                    string.Join(", ", fake.Events));
                Require(before.Operations.Single().Steps.Any(s => s.Name == "Redefinir TCP/IP" && s.Status.Contains("Falha")));
                workflow.Execute(new("resume", ExpectedPoint: before.Point)).GetAwaiter().GetResult();
                Require(fake.Adapter.Families.Single().DnsManual == false);
                fake.CurrentBoot = "boot-2";
                workflow.Execute(new("resume", ExpectedPoint: before.Point)).GetAwaiter().GetResult();
                Require(restartedStore.Read().Point == before.Point && restartedStore.Read().Pending is null && fake.Adapter.Families.Single().DnsManual);
                workflow.Execute(new("restore", ExpectedPoint: before.Point)).GetAwaiter().GetResult();
                Require(fake.Adapter.Families.Single() is { Dhcp: false, DnsManual: false } &&
                    fake.ReadTls("TLS 1.2").Entries() == original.Tls.Single().Entries());
                Require(restartedStore.Read().Operations.Last().Steps.Last().Status == "Concluído");
                var saved = restartedStore.Read();
                var a = new Operation(Guid.NewGuid(), DateTimeOffset.Now, "DF — Distrito Federal (SVRS)", "DF", null, [new("DNS", "Falha de DNS", "Falha")]);
                var b = new Operation(Guid.NewGuid(), DateTimeOffset.Now, a.Title, "DF", a.Id,
                    [new("DNS", "Concluído", "127.0.0.1", "Servidor respondeu à consulta."), new("TCP", "Concluído", "Porta acessível.", "TcpTestSucceeded=True")]);
                saved.Operations.AddRange([a, b]);
                restartedStore.Save(saved);
                var file = Path.Combine(temporary, "relatório.txt");
                MainForm.WriteReport(file, restartedStore.Read(), fake.CurrentBoot);
                var text = File.ReadAllText(file, new UTF8Encoding(false, true));
                Require(text.Contains("Antes/depois") && text.Contains("Distrito Federal (SVRS)") && text.Contains("RESUMO PARA O CHAMADO"));
            });
            Check("TLS isolado: chaves ausentes, restauração sem adaptadores e falha ao salvar", () =>
            {
                var fake = new SimulatedMachine();
                var tlsStore = new Store(Path.Combine(temporary, "tls"));
                var workflow = new Workflow(tlsStore, fake);
                workflow.Execute(new("tls", Protocols: ["SSL 3.0"])).GetAwaiter().GetResult();
                var id = tlsStore.Read().Point;
                var original = tlsStore.LoadPoint(id)!;
                Require(original.Adapters.Length == 0 && original.Tls.Single() is { ClientKey: false, ProtocolKey: false });
                workflow.Execute(new("restore", ExpectedPoint: id)).GetAwaiter().GetResult();
                Require(fake.ReadTls("SSL 3.0") is { ClientKey: false, ProtocolKey: false, Enabled: null });
                var obstructed = Path.Combine(temporary, "obstruido");
                Directory.CreateDirectory(obstructed);
                File.WriteAllText(Path.Combine(obstructed, "pontos"), "bloqueado");
                fake.Events.Clear();
                var blocked = new Store(obstructed);
                new Workflow(blocked, fake).Execute(new("winsock")).GetAwaiter().GetResult();
                Require(fake.Events.Count == 0 && blocked.Read().Operations.Single().Steps.Last().Status == "Falha");
            });
            if (Program.IsAdmin)
                Check("Processo administrativo e persistência via canal local, sem alterações na máquina", () =>
                {
                    var workerStore = new Store(Path.Combine(temporary, "worker"));
                    var result = Program.Elevated(new("restore"), workerStore).GetAwaiter().GetResult();
                    Require(result is null, result ?? "");
                    Require(workerStore.Read().Operations.Single().Steps.Single() is { Status: "Falha", Summary: "Ponto salvo indisponível." });
                });
            else rows.Add("PENDENTE · Processo administrativo. Rode a validação em uma sessão já elevada para incluir este teste.");
            Check("WinForms: navegação, PDV e Retaguarda, detalhes do teste, relatório e manutenção", () =>
            {
                ApplicationConfiguration.Initialize();
                using var form = new MainForm(stateStore, commands, diagnostics, new SimulatedMachine(), validation: true);
                form.Size = new Size(1024, 768);
                form.Show();
                Application.DoEvents();
                using (var icon = form.Icon!.ToBitmap())
                {
                    var blue = icon.GetPixel(icon.Width * 2 / 5, icon.Height / 5);
                    Require(icon.GetPixel(0, 0).A == 0 && blue.A > 200 && blue.B > blue.R,
                        "O ícone da janela não corresponde à arte com transparência.");
                }
                Require(!Buttons(form).Single(b => b.Text == "Home").Visible);
                Click("Retaguarda");
                Require(form.CurrentPage == MainForm.Page.Retaguarda);
                Require(Buttons(form).Single(b => b.Text.StartsWith("←")).Visible);
                Require(PageActions().Select(b => b.Text.Split('\n')[0])
                    .SequenceEqual(new[] { "DOME", "iMendes", "SEFAZ - NF-e", "Conciliação de cartão (Equals)", "Envio de SNGPC", "Relatorios BIG", "PlugPharma" }));
                Require(Children(form).OfType<Label>().All(label => !label.Text.Contains("DOME")));
                Click("SEFAZ - NF-e");
                Require(form.CurrentPage == MainForm.Page.SefazNfe);
                Require(Buttons(form).Count(b => Catalog.Ufs.Contains(b.Text.Split(' ')[0])) == 27);
                Click("←");
                Require(form.CurrentPage == MainForm.Page.Retaguarda);
                Click("←");
                Require(form.CurrentPage == MainForm.Page.Home && !Buttons(form).Single(b => b.Text.StartsWith("←")).Visible);
                Click("PDV");
                Require(form.CurrentPage == MainForm.Page.Pdv);
                Require(Buttons(form).Any(b => b.Text == "DermaClub"));
                Require(PageActions().Any(b => b.Text == "Epharma"));
                Require(PageActions().Any(b => b.Text == "Farmacias APP"));
                Require(Buttons(form).All(b => !b.Text.StartsWith("Teste de ping")));
                Click(Catalog.TrnPortalName);
                Require(form.CurrentPage == MainForm.Page.TrnPortal);
                Require(PageActions().Select(b => b.Text.Split('\n')[0])
                    .SequenceEqual(new[] { "Web service", "TRN Centre na máquina" }));
                Click("Web service");
                Require(form.CurrentPage == MainForm.Page.TrnWebService &&
                    Children(form).OfType<Label>().Any(label => label.Text.StartsWith("Aguardando a URL da API")));
                Click("←");
                Click("←");
                Require(form.CurrentPage == MainForm.Page.Pdv);
                Click("FIDELIDADE");
                Require(form.CurrentPage == MainForm.Page.Fidelity);
                Click("Comunicação com o BIG");
                Require(form.CurrentPage == MainForm.Page.FidelityBig);
                Require(PageActions().Count() == 85);
                var search = Children(form).OfType<TextBox>().Single();
                search.Text = "redermfarma";
                Application.DoEvents();
                Require(PageActions().Single().Text.Contains("redermfarma.bigconecta.com.br"));
                Click("←");
                Click("WEB Estabelecimento");
                Require(form.CurrentPage == MainForm.Page.FidelityWeb);
                Require(PageActions().Count() == 85);
                Click("←");
                Click("←");
                Require(form.CurrentPage == MainForm.Page.Pdv);
                Click("Convênio");
                Require(form.CurrentPage == MainForm.Page.Agreement);
                Click("Comunicação com o BIG");
                Require(form.CurrentPage == MainForm.Page.AgreementBig && PageActions().Count() == 36);
                Children(form).OfType<TextBox>().Single().Text = "177.39.144.50";
                Application.DoEvents();
                Require(PageActions().Single().Text.Contains("MONTE ALTO"));
                Click("←");
                Click("WEB Estabelecimento");
                Require(form.CurrentPage == MainForm.Page.AgreementWeb && PageActions().Count() == 36);
                Children(form).OfType<TextBox>().Single().Text = "hipersete";
                Application.DoEvents();
                Require(PageActions().Single().Text.Contains(":18080"));
                Click("←");
                Click("←");
                Require(form.CurrentPage == MainForm.Page.Pdv);
                Require(Buttons(form).Any(b => b.Text.StartsWith("Funcional Card")));
                Require(Buttons(form).Any(b => b.Text == "Licença Sistema BIG"));
                Require(Buttons(form).All(b => !b.Text.StartsWith("DOME")));
                Click("SEFAZ - NFC-e");
                Require(form.CurrentPage == MainForm.Page.Sefaz);
                Require(Buttons(form).Count(b => Catalog.Ufs.Contains(b.Text.Split(' ')[0])) == 27);
                Click("←");
                Click("Farmácia Popular");
                Require(Buttons(form).Count(b => b.Text.StartsWith("Farmácia Popular —")) == 2);
                Click("←");
                Click("←");
                Click("Ver resultados anteriores");
                var list = Children(form).OfType<ListView>().Single();
                var inline = Children(form).OfType<TextBox>().Single(box => box.AccessibleName == "Detalhes da etapa");
                Require(inline.Visible && inline.Text.Contains("TcpTestSucceeded=True"), "O último resultado técnico não apareceu na tela.");
                list.Items[0].Selected = true;
                Application.DoEvents();
                Require(inline.Text.Contains("Servidor respondeu à consulta."), "A saída técnica da etapa selecionada não apareceu.");
                Click("Gerar relatório");
                Require(form.CurrentPage == MainForm.Page.Report && Buttons(form).Any(b => b.Text == "Exportar TXT…"));
                var tabs = Children(form).OfType<TabControl>().Single();
                var summary = Children(tabs.TabPages[0]).OfType<RichTextBox>().Single();
                Require(summary.Text.Contains("Distrito Federal (SVRS)") && summary.Text.Contains("Porta acessível.") && !summary.Text.Contains("TcpTestSucceeded=True"));
                tabs.SelectedIndex = 1;
                Application.DoEvents();
                var details = Children(tabs.TabPages[1]).OfType<RichTextBox>().Single();
                Require(details.Visible && details.Text.Contains("TcpTestSucceeded=True") && details.Text.Contains("Antes e depois"));
                Click("←");
                Click("←");
                Click("Limpeza de rede");
                Require(form.CurrentPage == MainForm.Page.Network);
                Click("Teste de ping");
                Require(form.CurrentPage == MainForm.Page.Ping && Buttons(form).Any(b => b.Text.StartsWith("Internet local")));
                Click("Endereço manual");
                Require(form.CurrentPage == MainForm.Page.ManualPing && Children(form).OfType<TextBox>().Single().AccessibleName == "Endereço para ping");
                Click("Home");
                Require(form.CurrentPage == MainForm.Page.Home && !Buttons(form).Single(b => b.Text == "Home").Visible);
                form.Back();
                Require(form.CurrentPage == MainForm.Page.Home, "Home deve limpar o histórico de navegação.");
                Click("Limpeza de rede");
                Click("Tracert");
                Require(form.CurrentPage == MainForm.Page.Trace && Children(form).OfType<ComboBox>().Single().Items.Count > 27);
                Require(!Buttons(form).Single(b => b.Text == "Executar tracert").Enabled);
                Click("←");
                Require(form.CurrentPage == MainForm.Page.Network);
                Require(Children(form).OfType<ComboBox>().Single(box => box.AccessibleName == "Adaptador de rede").Text.Contains("PDV simulado"));
                var networkDetails = Children(form).OfType<TextBox>().Single(box => box.AccessibleName == "Dados técnicos do adaptador");
                Require(!networkDetails.Visible && Children(form).OfType<Label>().Any(label => label.Text.Contains("IP manual · DNS automático")));
                Click("Ver dados da rede");
                Require(networkDetails.Visible && networkDetails.Text.Contains("192.0.2.20"));
                Click("Ocultar dados da rede");
                Require(!networkDetails.Visible);
                Click("Configurar TLS/SSL");
                Require(form.CurrentPage == MainForm.Page.Tls);
                Require(Children(form).OfType<CheckBox>().Count() == 4 && Children(form).OfType<CheckBox>().All(b => !b.Checked));
                form.Size = new Size(819, 614);
                Application.DoEvents();
                Require(Children(form).OfType<Panel>().Any(p => p.AutoScroll));
                form.Size = new Size(683, 512);
                Click("←");
                Click("←");
                Click("PDV");
                Click("SEFAZ");
                var viewport = Children(form).OfType<Panel>().Single(p => p.AutoScroll);
                var tocantins = Buttons(form).Single(b => b.Text.StartsWith("TO —"));
                viewport.ScrollControlIntoView(tocantins);
                Application.DoEvents();
                Require(viewport.RectangleToScreen(viewport.ClientRectangle).Contains(tocantins.PointToScreen(tocantins.ClientRectangle.Location)),
                    "O último cartão da grade ficou fora da área rolável.");
                void Click(string starts)
                {
                    Buttons(form).First(b => b.Text.StartsWith(starts, StringComparison.Ordinal)).PerformClick();
                    Application.DoEvents();
                }
                IEnumerable<Button> PageActions() => Buttons(form).Where(b =>
                    b.Visible && b.AccessibleName != "Voltar" && b.Text != "Home");
            });
            File.WriteAllLines(output, rows, new UTF8Encoding(true));
            return failures == 0 ? 0 : 1;
        }
        finally { if (Directory.Exists(temporary)) Directory.Delete(temporary, recursive: true); }
    }

    public static async Task<int> PublicTargets(string results, Diagnostics diagnostics, string? targetId = null)
    {
        var catalog = Catalog.Load(Program.CatalogPath);
        var targets = targetId switch
        {
            null => catalog.FarmaciaPopular.Concat(catalog.Integracoes.Where(t => t.Id is "funcional" or "ifood" or "licenca-big"))
                .Concat(catalog.Retaguarda),
            "dome" or "imendes" => catalog.RetaguardaFor(targetId),
            _ => catalog.All.Where(t => t.Id == targetId)
        };
        if (!targets.Any()) return 2;
        var operations = await Task.WhenAll(targets
            .Select(async target =>
            {
                var operation = new Operation(Guid.NewGuid(), DateTimeOffset.Now, target.Label, target.Id, null, []);
                await diagnostics.Test(target, operation.Steps.Add, default);
                return operation;
            }));
        MainForm.WriteReport(results, new State(operations.ToList()), "");
        return 0;
    }

    private static IEnumerable<Control> Children(Control control) => control.Controls.Cast<Control>().SelectMany(c => Children(c).Prepend(c));
    private static IEnumerable<Button> Buttons(Control control) => Children(control).OfType<Button>();
    private static void Require(bool condition, string message = "Resultado divergente do esperado.")
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class SimulatedMachine : IMachine
    {
        public string CurrentBoot = "boot-1";
        public List<string> Events { get; } = [];
        public Adapter Adapter = new(Guid.NewGuid(), "PDV simulado", "Up",
            [new Family("IPv4", false, "Disabled", false, ["192.0.2.1"], [],
                [new("192.0.2.20", 24, false)], [new("192.0.2.20", 24, false)], [new("192.0.2.1", 10)], [new("192.0.2.1", 10)])]);
        private readonly Dictionary<string, TlsState> tls = new()
        {
            ["TLS 1.2"] = new("TLS 1.2", true, true, new(Microsoft.Win32.RegistryValueKind.String, JsonSerializer.SerializeToElement("antigo")), null)
        };
        public Task<string> Boot() => Task.FromResult(CurrentBoot);
        public Task<Adapter[]> Adapters() { Events.Add("snapshot"); return Task.FromResult(new[] { Adapter }); }
        public Task<Step> Firewall(CancellationToken token = default) { Events.Add("firewall"); return Task.FromResult(new Step("Firewall", "Concluído", "Consulta simulada.")); }
        public Task<Step> Compare(string host, string? server, CancellationToken token = default) { Events.Add(server ?? "dns-atual"); return Task.FromResult(new Step("DNS", "Concluído", host)); }
        public Task<Step> RunNetwork(string action)
        {
            Events.Add(action);
            return Task.FromResult(action == "ip" ? new Step("Redefinir TCP/IP", "Falha ou execução parcial", "Falha simulada.")
                : new Step(action, "Concluído", "Simulado."));
        }
        public Task<Step> PublicDns(Guid id)
        {
            Require(Adapter.Id == id);
            Adapter = Adapter with { Families = [Adapter.Families.Single() with { DnsManual = true, StaticDns = ["8.8.8.8", "1.1.1.1"] }] };
            return Task.FromResult(new Step("Aplicar DNS público", "Concluído", "Simulado."));
        }
        public Task<Step> RestoreAdapter(Adapter adapter, bool restoreIp)
        {
            Require(Adapter.Id == adapter.Id && restoreIp);
            Adapter = adapter;
            return Task.FromResult(new Step("Restaurar adaptador", "Concluído", "Simulado."));
        }
        public bool Supports(string protocol) => protocol is not ("TLS 1.3" or "SSL 2.0");
        public TlsState ReadTls(string protocol) => tls.TryGetValue(protocol, out var state) ? state : new(protocol, false, false, null, null);
        public void EnableTls(string protocol)
        {
            Events.Add($"enable {protocol}");
            tls[protocol] = new(protocol, true, true, new(Microsoft.Win32.RegistryValueKind.DWord, JsonSerializer.SerializeToElement(1)),
                new(Microsoft.Win32.RegistryValueKind.DWord, JsonSerializer.SerializeToElement(0)));
        }
        public void RestoreTls(TlsState snapshot) => tls[snapshot.Protocol] = snapshot;
    }
}
