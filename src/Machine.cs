using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ComunicacaoChecker;

internal sealed record IpAddressState(string Address, int Prefix, bool SkipAsSource);
internal sealed record Gateway(string Address, int Metric);
internal sealed record Family(string Name, bool Dhcp, string RouterDiscovery, bool DnsManual, string[] Dns, string[] StaticDns,
    IpAddressState[] Active, IpAddressState[] Manual, Gateway[] ActiveGateways, Gateway[] Gateways)
{
    [System.Text.Json.Serialization.JsonPropertyName("family")]
    public string Name { get; init; } = Name;
    public string Describe() =>
        $"{Name} · DHCP {(Dhcp ? "ativo" : "desativado")}" +
        (Name == "IPv6" ? $" · Roteador {RouterDiscovery}" : "") +
        $"\n  IPs atuais: {List(Active.Select(a => $"{a.Address}/{a.Prefix}"))}" +
        $"\n  IPs fixos: {List(Manual.Select(a => $"{a.Address}/{a.Prefix}"))}" +
        $"\n  Gateways: {List(ActiveGateways.Select(g => g.Address))}" +
        $"\n  DNS {(DnsManual ? "manual" : "automático")}: {List(DnsManual ? StaticDns : Dns)}";
    private static string List(IEnumerable<string> items) => items.Any() ? string.Join(", ", items) : "—";
}

internal sealed record Adapter(Guid Id, string Name, string Status, Family[] Families)
{
    public override string ToString() => $"{Name} · {Status}";
    public string Describe() => $"{this} [{Id}]\n{string.Join("\n", Families.Select(f => f.Describe()))}";
}
internal sealed record RegistryValue(RegistryValueKind Kind, JsonElement Data)
{
    public bool IsDword(int value) => Kind == RegistryValueKind.DWord && Data.TryGetInt32(out var actual) && actual == value;
    public string Describe() => Kind is RegistryValueKind.DWord or RegistryValueKind.QWord
        ? $"{Kind} {Data.GetRawText()}" : $"{Kind} [valor ocultado]";
    public bool Matches(RegistryValue? other) => other is not null && Kind == other.Kind &&
        JsonSerializer.Serialize(Data) == JsonSerializer.Serialize(other.Data);
    public object Value() => Kind switch
    {
        RegistryValueKind.DWord => Data.GetInt32(), RegistryValueKind.QWord => Data.GetInt64(),
        RegistryValueKind.String or RegistryValueKind.ExpandString => Data.GetString()!,
        RegistryValueKind.MultiString => Data.Deserialize<string[]>()!,
        RegistryValueKind.Binary or RegistryValueKind.None => Data.GetBytesFromBase64(),
        _ => throw new InvalidDataException("Tipo de valor do Registro não reconhecido.")
    };
}
internal sealed record TlsState(string Protocol, bool ProtocolKey, bool ClientKey, RegistryValue? Enabled, RegistryValue? DisabledByDefault)
{
    public bool ExplicitlyEnabled => Enabled?.IsDword(1) == true && DisabledByDefault?.IsDword(0) == true;
    public string Describe(bool supported) => !supported ? "Sem suporte" :
        Enabled is { Kind: RegistryValueKind.DWord } && Enabled.Data.TryGetInt32(out var value)
            ? value == 0 ? "Desabilitado por configuração" : "Habilitado por configuração"
            : Enabled is not null || DisabledByDefault is { Kind: not RegistryValueKind.DWord }
                ? "Configuração não reconhecida"
                : DisabledByDefault?.IsDword(1) == true ? "Desabilitado por configuração" : "Padrão do Windows";
    public bool Matches(TlsState other) => ProtocolKey == other.ProtocolKey && ClientKey == other.ClientKey &&
        (Enabled is null ? other.Enabled is null : Enabled.Matches(other.Enabled)) &&
        (DisabledByDefault is null ? other.DisabledByDefault is null : DisabledByDefault.Matches(other.DisabledByDefault));
    public string Entries() => $"Chave do protocolo: {(ProtocolKey ? "existe" : "ausente")} · Client: {(ClientKey ? "existe" : "ausente")}" +
        $"\nEnabled: {Enabled?.Describe() ?? "ausente"} · DisabledByDefault: {DisabledByDefault?.Describe() ?? "ausente"}";
}
internal sealed record Point(Guid Id, DateTimeOffset Time, string Reason, bool RestoreIp, Adapter[] Adapters, TlsState[] Tls)
{
    public string Describe() => $"Salvo em {Time:dd/MM/yyyy HH:mm:ss zzz} · {Reason}\n\n" +
        string.Join("\n\n", Adapters.Select(a => a.Describe()).Concat(Tls.Select(t => $"{t.Protocol} / Client\n{t.Entries()}")));
}

internal interface IMachine
{
    Task<string> Boot();
    Task<Adapter[]> Adapters();
    Task<Step> Firewall(CancellationToken token = default);
    Task<Step> Compare(string host, string? server, CancellationToken token = default);
    Task<Step> RunNetwork(string action);
    Task<Step> PublicDns(Guid adapter);
    Task<Step> RestoreAdapter(Adapter adapter, bool restoreIp);
    bool Supports(string protocol);
    TlsState ReadTls(string protocol);
    void EnableTls(string protocol);
    void RestoreTls(TlsState snapshot);
}

internal sealed partial class WindowsMachine(Commands commands, Diagnostics diagnostics) : IMachine
{
    public static readonly string[] Modern = ["TLS 1.2", "TLS 1.3"];
    public static readonly string[] Legacy = ["TLS 1.0", "TLS 1.1", "SSL 2.0", "SSL 3.0"];
    public static readonly string[] Protocols = [..Modern, ..Legacy];
    private const string ProtocolRoot = @"SYSTEM\CurrentControlSet\Control\SecurityProviders\SCHANNEL\Protocols";
    private static readonly Lazy<string> Script = new(() =>
    {
        using var stream = typeof(WindowsMachine).Assembly.GetManifestResourceStream("ComunicacaoChecker.Rede.ps1")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });
    private Task<CommandResult> Shell(string action, object? arg = null, int seconds = 45, CancellationToken token = default) =>
        commands.Shell(Script.Value, action, arg is null ? "" : JsonSerializer.Serialize(arg, Store.Json), seconds, token);

    public async Task<string> Boot()
    {
        var result = await Shell("boot");
        if (!result.Ok || !DateTimeOffset.TryParse(result.Output.Trim(), CultureInfo.InvariantCulture, out var boot))
            throw new InvalidOperationException(result.Interrupted ?? "Não foi possível consultar o último início do Windows.");
        return boot.ToUniversalTime().ToString("o");
    }

    public Task<Adapter[]> Adapters() => QueryAdapters(null);
    internal async Task<Adapter[]> QueryAdapters(Guid? id)
    {
        var result = await Shell("snapshot", id is null ? null : new { id }, seconds: 75);
        if (!result.Ok) throw new InvalidOperationException(result.Interrupted ?? result.Error.Trim());
        return JsonSerializer.Deserialize<Adapter[]>(result.Output, Store.Json) ??
            throw new InvalidDataException("A consulta de adaptadores retornou dados incompletos.");
    }
    public async Task<Step> Firewall(CancellationToken token = default) =>
        Result("Firewall", await Shell("firewall", token: token), "Consulta dos perfis ativos e registros de bloqueio.");
    public Task<Step> Compare(string host, string? server, CancellationToken token = default) => diagnostics.Dns(host, server, token);
    public async Task<Step> PublicDns(Guid adapter) =>
        Result("Aplicar DNS público", await Shell("public-dns", new { id = adapter }), "DNS IPv4 verificado em ordem: 8.8.8.8, 1.1.1.1.");
    public async Task<Step> RestoreAdapter(Adapter adapter, bool restoreIp) =>
        Result($"Restaurar {adapter.Name}", await Shell("restore", new { adapter, restoreIp }, 100), "Parâmetros verificados.");

    public async Task<Step> RunNetwork(string action)
    {
        if (action == "flush")
            return Result("Limpar cache DNS", await commands.Run(Commands.SystemExe("ipconfig.exe"), ["/flushdns"], 25), "Cache DNS limpo.");
        if (action == "winsock")
            return Result("Redefinir Winsock", await commands.Run(Commands.SystemExe("netsh.exe"), ["winsock", "reset"], 35), "Reinicie o Windows.");
        if (action != "ip") throw new ArgumentOutOfRangeException(nameof(action));
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Logs", "ComunicacaoChecker");
        Directory.CreateDirectory(folder);
        var log = Path.Combine(folder, $"tcpip-{Guid.NewGuid():N}.log");
        var result = await commands.Run(Commands.SystemExe("netsh.exe"), ["int", "ip", "reset", log], 45);
        var step = result.Interrupted is null && NetshReset.OnlyProtectedKeyDenied(result.Exit, result.Details)
            ? new Step("Redefinir TCP/IP", "Concluído",
                "Reinicie o Windows. Uma chave protegida do sistema não foi redefinida (aviso comum do netsh, sem impacto).", result.Details)
            : Result("Redefinir TCP/IP", result, "Reinicie o Windows.");
        return step with { Details = $"{step.Details}\nArquivo de log: {log}" };
    }

    private static Step Result(string name, CommandResult result, string success)
    {
        var details = result.Details;
        if (result.Interrupted is not null) return new(name, result.Interrupted, "Comando interrompido.", details);
        if (!result.Ok || (name.StartsWith("Redefinir", StringComparison.Ordinal) && PartialFailure().IsMatch(details)))
            return new(name, "Falha ou execução parcial", $"Verifique a saída do comando (código {result.Exit?.ToString() ?? "indisponível"}).", details);
        if (details.Length == 0) return new(name, "Inconclusivo", "O comando terminou sem saída.");
        return new(name, "Concluído", success, details);
    }
    [GeneratedRegex(@"(?im)access (?:is )?denied|acesso (?:é )?negado|failed|falhou|falha ao|insufficient")]
    private static partial Regex PartialFailure();

    public bool Supports(string protocol)
    {
        var os = Environment.OSVersion.Version;
        return protocol switch
        {
            "TLS 1.3" => os.Major >= 10 && (os.Build == 20348 || os.Build >= 22000),
            "TLS 1.2" or "TLS 1.1" => os >= new Version(6, 1) ||
                (os is { Major: 6, Minor: 0 } && Environment.OSVersion.ServicePack == "Service Pack 2"),
            "TLS 1.0" or "SSL 3.0" => true,
            "SSL 2.0" => os.Major < 10 || os.Build < 14393, _ => false
        };
    }

    public TlsState ReadTls(string protocol)
    {
        using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var parent = root.OpenSubKey(TlsPath(protocol));
        using var key = parent?.OpenSubKey("Client");
        return new(protocol, parent is not null, key is not null, ReadValue(key, "Enabled"), ReadValue(key, "DisabledByDefault"));
    }
    private static RegistryValue? ReadValue(RegistryKey? key, string name)
    {
        if (key is null || !key.GetValueNames().Contains(name, StringComparer.OrdinalIgnoreCase)) return null;
        var value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)
            ?? throw new InvalidDataException($"Não foi possível ler {name}.");
        var entry = new RegistryValue(key.GetValueKind(name), JsonSerializer.SerializeToElement(value));
        _ = entry.Value();
        return entry;
    }

    public void EnableTls(string protocol)
    {
        if (!Supports(protocol)) throw new InvalidOperationException("O protocolo não tem suporte nesta versão do Windows.");
        using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = root.CreateSubKey(TlsPath(protocol) + @"\Client");
        key.SetValue("Enabled", 1, RegistryValueKind.DWord);
        key.SetValue("DisabledByDefault", 0, RegistryValueKind.DWord);
        key.Flush();
    }

    public void RestoreTls(TlsState state)
    {
        var enabled = state.Enabled?.Value();
        var disabled = state.DisabledByDefault?.Value();
        using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        var path = TlsPath(state.Protocol);
        using (var parent = state.ProtocolKey ? root.CreateSubKey(path) : root.OpenSubKey(path, writable: true))
        {
            if (parent is not null)
            {
                using (var key = state.ClientKey ? parent.CreateSubKey("Client") : parent.OpenSubKey("Client", writable: true))
                {
                    if (key is not null)
                    {
                        if (enabled is null) key.DeleteValue("Enabled", false);
                        else key.SetValue("Enabled", enabled, state.Enabled!.Kind);
                        if (disabled is null) key.DeleteValue("DisabledByDefault", false);
                        else key.SetValue("DisabledByDefault", disabled, state.DisabledByDefault!.Kind);
                        key.Flush();
                        if (!state.ClientKey && key.ValueCount == 0 && key.SubKeyCount == 0)
                            parent.DeleteSubKey("Client", false);
                    }
                }
                if (!state.ProtocolKey && parent.ValueCount == 0 && parent.SubKeyCount == 0)
                    root.DeleteSubKey(path, false);
            }
        }
    }
    private static string TlsPath(string protocol) => Protocols.Contains(protocol) ?
        $@"{ProtocolRoot}\{protocol}" : throw new InvalidDataException("Protocolo desconhecido.");
}
