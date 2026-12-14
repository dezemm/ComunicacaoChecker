using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ComunicacaoChecker;

internal sealed record Target(string Id, string Nome, string? Host, int? Porta, string? Url, string? Uf, string? Autorizador)
{
    public string Label => Uf is not null
        ? $"{(Id.StartsWith("nfe-", StringComparison.Ordinal) ? "NF-e" : "NFC-e")} · {Uf} — {Nome} ({Autorizador})"
        : PartnerCatalog.Category(Id) is { } category ? $"{category} · {Nome} ({Host})"
        : Nome;
    public bool Configured => !string.IsNullOrWhiteSpace(Host) || Porta is not null || !string.IsNullOrWhiteSpace(Url);

    public void Validate()
    {
        if (!Configured) return;
        if (Host is null || !ValidHost(Host) || Porta is null or < 1 or > 65535)
            throw new InvalidDataException("Informe um host ou IP válido e uma porta de 1 a 65535.");
        if (string.IsNullOrWhiteSpace(Url)) return;
        var allowHttp = Id is "relatorios-big" or "plugpharma" || Id.StartsWith("imendes-", StringComparison.Ordinal) ||
            PartnerCatalog.Category(Id) is not null;
        if (Url.Any(char.IsControl) || Url != Url.Trim() || !Uri.TryCreate(Url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && !(allowHttp && uri.Scheme == Uri.UriSchemeHttp)) ||
            uri.UserInfo.Length != 0 || uri.Fragment.Length != 0 ||
            (uri.Query.Length != 0 && !uri.Query.Equals("?wsdl", StringComparison.OrdinalIgnoreCase)) ||
            !uri.IdnHost.Trim('[', ']').TrimEnd('.').Equals(Host.TrimEnd('.'), StringComparison.OrdinalIgnoreCase)
            || uri.Port != Porta)
            throw new InvalidDataException($"Use {(allowHttp ? "HTTP ou HTTPS" : "HTTPS")} com o mesmo host e porta, sem credenciais, fragmentos ou parâmetros. A consulta ?wsdl é aceita.");
    }

    public static bool ValidHost(string host)
    {
        if (host.Length is < 1 or > 253) return false;
        if (Regex.IsMatch(host, @"\A[a-fA-F0-9:.]+(?:%\d+)?\z") && IPAddress.TryParse(host, out _)) return true;
        var name = host.EndsWith('.') ? host[..^1] : host;
        return Regex.IsMatch(name, @"\A[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)*\z");
    }
}

internal sealed record Catalog(Target[] Integracoes, Target[] Sefaz, Target[] FarmaciaPopular, Target[] Retaguarda, Target[] SefazNfe)
{
    internal const string TrnTerminalPrefix = "trn-terminal-";
    internal const string TrnPortalName = "Portal da drogaria (TRN CENTRE)";
    internal static IReadOnlyList<Target> TrnTerminals { get; } =
        new (string Name, int FirstPort)[] { ("stc0201", 5002), ("stc0202", 5002), ("stc0301", 5002), ("stc0302", 5002), ("stc0000", 6002) }
            .SelectMany(server =>
            {
                var host = $"{server.Name}.trncentre.com.br";
                return Enumerable.Range(server.FirstPort, 5).Select(port => new Target(
                    $"{TrnTerminalPrefix}{server.Name}-{port}", $"TRN CENTRE · {host}:{port}", host, port, null, null, null));
            })
            .ToArray();

    public static readonly string[] Ufs = "AC AL AP AM BA CE DF ES GO MA MT MS MG PA PB PR PE PI RJ RN RS RO RR SC SP SE TO".Split(' ');
    private static readonly Target BigLicense = new("licenca-big", "Licença Sistema BIG", "api.linx.com.br", 443,
        "https://api.linx.com.br/app-licensing", null, null);
    private static readonly Target DermaClub = new("dermaclub", "DermaClub", "gateway.zicardapi.com.br", 443,
        "https://gateway.zicardapi.com.br/trackingsales/v03/autorizador/", null, null);
    private static readonly Target Epharma = new("epharma", "Epharma", "api.epharma.com.br", 443,
        "https://api.epharma.com.br/", null, null);
    private static readonly Target FarmaciasApp = new("farmacias-app", "Farmacias APP", "api.farmaciasapp.com.br", 443,
        "https://api.farmaciasapp.com.br", null, null);
    private static readonly Target DefaultTef = new("tef", "TEF", "tef-stlb01.linxsaas.com.br", 7800, null, null, null);
    // Produção, serviço NFeStatusServico 4.00 do Portal Nacional da NF-e.
    private static readonly Dictionary<string, string> NfeStatusEndpoints = new(StringComparer.Ordinal)
    {
        ["AM"] = "https://nfe.sefaz.am.gov.br/services2/services/NfeStatusServico4",
        ["BA"] = "https://nfe.sefaz.ba.gov.br/webservices/NFeStatusServico4/NFeStatusServico4.asmx",
        ["GO"] = "https://nfe.sefaz.go.gov.br/nfe/services/NFeStatusServico4?wsdl",
        ["MG"] = "https://nfe.fazenda.mg.gov.br/nfe2/services/NFeStatusServico4",
        ["MS"] = "https://nfe.sefaz.ms.gov.br/ws/NFeStatusServico4",
        ["MT"] = "https://nfe.sefaz.mt.gov.br/nfews/v2/services/NfeStatusServico4?wsdl",
        ["PE"] = "https://nfe.sefaz.pe.gov.br/nfe-service/services/NFeStatusServico4",
        ["PR"] = "https://nfe.sefa.pr.gov.br/nfe/NFeStatusServico4?wsdl",
        ["RS"] = "https://nfe.sefazrs.rs.gov.br/ws/NfeStatusServico/NfeStatusServico4.asmx",
        ["SP"] = "https://nfe.fazenda.sp.gov.br/ws/nfestatusservico4.asmx",
        ["SVAN"] = "https://www.sefazvirtual.fazenda.gov.br/NFeStatusServico4/NFeStatusServico4.asmx",
        ["SVRS"] = "https://nfe.svrs.rs.gov.br/ws/NfeStatusServico/NfeStatusServico4.asmx",
    };
    private static readonly Target[] DefaultRetaguarda =
    [
        new("dome-linx", "DOME — Linx", "dome.linx.com.br", 443, "https://dome.linx.com.br/integracao/api/", null, null),
        new("dome-azure", "DOME — Azure", "domeapi-prod.azurewebsites.net", 443, "https://domeapi-prod.azurewebsites.net/api/", null, null),
        new("imendes-status", "iMendes — GetStatusCliente", "consultatributos.com.br", 8080, "http://consultatributos.com.br:8080/api/v1/public/GetStatusCliente/", null, null),
        new("imendes-federal", "iMendes — Federal", "consultatributos.com.br", 8080, "http://consultatributos.com.br:8080/api/v1/public/Federal", null, null),
        new("imendes-estadual", "iMendes — EstadualConfigTrib", "consultatributos.com.br", 8080, "http://consultatributos.com.br:8080/api/v1/public/EstadualConfigTrib", null, null),
        new("imendes-dados", "iMendes — EnviaRecebeDados", "consultatributos.com.br", 8080, "http://consultatributos.com.br:8080/api/v1/public/EnviaRecebeDados", null, null),
        new("equals", "Conciliação de cartão (Equals)", "ws-conciliacao.linxsaas.com.br", 443,
            "https://ws-conciliacao.linxsaas.com.br/ws_RelatoriosConciliacao.asmx?WSDL", null, null),
        new("sngpc", "Envio de SNGPC", "sngpc.anvisa.gov.br", 443, "https://sngpc.anvisa.gov.br/webservice/sngpc.asmx", null, null),
        new("relatorios-big", "Relatorios BIG", "relatorios.bigsistemas.com.br", 80,
            "http://relatorios.bigsistemas.com.br/wsrelatorios.asmx", null, null),
        new("plugpharma", "PlugPharma", "plug.linxfarma.com", 8080,
            "http://plug.linxfarma.com:8080/palas.server.webservice.transmissao/TransmissaoWS?wsdl", null, null)
    ];

    public static Catalog Load(string path)
    {
        var catalog = JsonSerializer.Deserialize<Catalog>(File.ReadAllText(path), Store.Json)
            ?? throw new InvalidDataException("Cadastro de integrações vazio.");
        if (catalog.Integracoes is { } integrations)
            catalog = catalog with
            {
                Integracoes = [..integrations, ..new[] { BigLicense, DermaClub, Epharma, FarmaciasApp }
                    .Where(registered => !integrations.Any(t => t?.Id == registered.Id))]
            };
        if (catalog.Integracoes?.Any(t => t is { Id: "tef", Configured: false }) == true)
            catalog = catalog with
            {
                Integracoes = catalog.Integracoes.Select(t => t is { Id: "tef", Configured: false }
                    ? DefaultTef with { Nome = t.Nome } : t).ToArray()
            };
        var retaguarda = catalog.Retaguarda ?? [];
        catalog = catalog with
        {
            Retaguarda = [..retaguarda, ..DefaultRetaguarda.Where(registered => !retaguarda.Any(t => t?.Id == registered.Id))]
        };
        if (catalog.Integracoes is null || catalog.Sefaz is null || catalog.FarmaciaPopular is null ||
            !catalog.Integracoes.Select(t => t?.Id).Order().SequenceEqual(new[] { "dermaclub", "epharma", "farmacias-app", "funcional", "ifood", "licenca-big", "qr", "rv", "tef" }) ||
            !catalog.FarmaciaPopular.Select(t => t?.Id).Order().SequenceEqual(new[] { "farmacia-homologacao", "farmacia-producao" }) ||
            !catalog.Retaguarda.Select(t => t?.Id).Order().SequenceEqual(DefaultRetaguarda.Select(t => t.Id).Order()) ||
            !catalog.Sefaz.Select(t => t?.Id).Order().SequenceEqual(Ufs.Order()) ||
            catalog.Sefaz.Any(t => t.Id != t.Uf || string.IsNullOrWhiteSpace(t.Autorizador)))
            throw new InvalidDataException("Confira as integrações do PDV, os destinos da Retaguarda, os ambientes de Farmácia Popular e as 27 UFs com autorizador.");
        if (catalog.SefazNfe is null)
            catalog = catalog with { SefazNfe = catalog.Sefaz.Select(DefaultNfeTarget).ToArray() };
        if (!catalog.SefazNfe.Select(t => t?.Id).Order().SequenceEqual(Ufs.Select(uf => $"nfe-{uf}").Order()) ||
            catalog.SefazNfe.Any(t => t.Uf is null || t.Id != $"nfe-{t.Uf}" || string.IsNullOrWhiteSpace(t.Autorizador) || !t.Configured))
            throw new InvalidDataException("Confira as 27 UFs de NF-e e seus autorizadores na seção sefazNfe.");
        if (catalog.All.Any(t => string.IsNullOrWhiteSpace(t.Nome) || t.Nome.Any(char.IsControl) || t.Autorizador?.Any(char.IsControl) == true))
            throw new InvalidDataException("O nome e o autorizador devem ser textos válidos.");
        return catalog;
    }

    private static Target DefaultNfeTarget(Target state)
    {
        var uf = state.Id;
        var authorizer = uf == "MA" ? "SVAN" : NfeStatusEndpoints.ContainsKey(uf) ? uf : "SVRS";
        var url = NfeStatusEndpoints[authorizer];
        return new($"nfe-{uf}", state.Nome, new Uri(url).Host, 443, url, uf, authorizer);
    }

    public IEnumerable<Target> All => Integracoes.Concat(Sefaz).Concat(FarmaciaPopular).Concat(Retaguarda).Concat(SefazNfe)
        .Concat(PartnerCatalog.Fidelity.All).Concat(PartnerCatalog.Agreement.All).Concat(TrnTerminals);
    public IEnumerable<Target> RetaguardaFor(string integration) =>
        Retaguarda.Where(t => t.Id.StartsWith(integration + "-", StringComparison.Ordinal));
}

internal sealed record Step(string Name, string Status, string Summary, string Details = "");
internal sealed record Operation(Guid Id, DateTimeOffset Time, string Title, string? TargetId, Guid? Previous, List<Step> Steps);
internal sealed record PendingDns(Guid Adapter, string Boot);
internal sealed record State(List<Operation> Operations, Guid? Point = null, string? RestartBoot = null,
    PendingDns? Pending = null)
{
    public bool NeedsRestart(string boot) => RestartBoot is not null && (boot.Length == 0 || RestartBoot == boot);
}

internal interface IOperationStore
{
    State Read();
    void Save(State state);
    Point? LoadPoint(Guid? id);
    void SavePoint(Point point);
}

internal sealed class Store(string root) : IOperationStore
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    public string Root { get; } = root;
    public State Read() => Read<State>("operacao.json") ?? new State([]);
    public void Save(State state) => Write("operacao.json", state);
    public Point? LoadPoint(Guid? id) => id is Guid value ? Read<Point>($"pontos/{value:N}.json") : null;
    public void SavePoint(Point point) => Write($"pontos/{point.Id:N}.json", point);
    private T? Read<T>(string name)
    {
        var file = Path.Combine(Root, name);
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return JsonSerializer.Deserialize<T>(stream, Json) ?? throw new InvalidDataException("Arquivo local vazio.");
        }
        catch (FileNotFoundException) { return default; }
        catch (DirectoryNotFoundException) { return default; }
    }

    private void Write<T>(string name, T data)
    {
        var file = Path.Combine(Root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, data, Json);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, file, overwrite: true);
        }
        finally { File.Delete(temp); }
    }
}

internal static class Report
{
    private const int SummaryLimit = 8;

    public static IEnumerable<Operation> Recent(State state) => state.Operations.TakeLast(SummaryLimit).Reverse();
    public static string FirstLine(Step step) => step.Summary.Split('\n', 2)[0].TrimEnd('\r');
    public static string Pending(State state, string boot) =>
        $"Reinício do Windows {(state.NeedsRestart(boot) ? "pendente" : "sem pendência")}  ·  " +
        $"Aplicação de DNS {(state.Pending is null ? "sem pendência" : "pendente")}";

    public static IEnumerable<(Step Before, Step After)> Changes(Operation previous, Operation current) =>
        from step in current.Steps
        let before = previous.Steps.Find(s => s.Name == step.Name)
        where before is not null
        select (before, step);

    public static string Summary(State state, string boot)
    {
        var text = new StringBuilder();
        text.AppendLine("RESUMO PARA O CHAMADO")
            .AppendLine(Pending(state, boot))
            .AppendLine();
        if (state.Operations.Count == 0) text.AppendLine("Nenhuma operação registrada.");
        if (state.Operations.Count > SummaryLimit)
            text.AppendLine($"Últimas {SummaryLimit} de {state.Operations.Count} operações.").AppendLine();
        foreach (var item in Recent(state))
        {
            text.AppendLine($"{item.Time:dd/MM HH:mm} — {item.Title}");
            foreach (var step in item.Steps)
                text.AppendLine($"  {step.Name} [{step.Status}] {FirstLine(step)}");
            text.AppendLine();
        }
        return text.ToString();
    }

    public static string Compose(State state, string boot)
    {
        var text = new StringBuilder();
        text.AppendLine("COMUNICAÇÃO CHECKER — PDV E RETAGUARDA")
            .AppendLine($"Gerado em {DateTimeOffset.Now:dd/MM/yyyy HH:mm:ss zzz} • Máquina {Environment.MachineName}")
            .AppendLine(new string('─', 64))
            .AppendLine().Append(Summary(state, boot))
            .AppendLine(new string('─', 64))
            .AppendLine("DETALHES TÉCNICOS").AppendLine();
        foreach (var item in state.Operations.AsEnumerable().Reverse())
        {
            text.AppendLine(item.Title)
                .AppendLine($"{item.Time:dd/MM/yyyy HH:mm:ss zzz} · Operação {item.Id}");
            foreach (var step in item.Steps)
            {
                text.AppendLine($"  {step.Name} [{step.Status}]");
                Block(step.Summary);
                if (!string.IsNullOrWhiteSpace(step.Details) && step.Details.Trim() != step.Summary.Trim())
                    Block(step.Details);
                text.AppendLine();
            }
            var previous = state.Operations.Find(o => o.Id == item.Previous);
            if (previous is not null)
            {
                text.AppendLine($"  Antes/depois • teste anterior em {previous.Time:dd/MM/yyyy HH:mm:ss zzz}");
                foreach (var (before, after) in Changes(previous, item))
                {
                    text.AppendLine($"  {after.Name}");
                    Block($"Antes [{before.Status}] {before.Summary}");
                    Block($"Depois [{after.Status}] {after.Summary}");
                }
            }
            text.AppendLine();
        }
        return text.ToString();

        void Block(string value)
        {
            foreach (var line in value.ReplaceLineEndings("\n").Split('\n'))
                text.Append("    ").AppendLine(line);
        }
    }
}
