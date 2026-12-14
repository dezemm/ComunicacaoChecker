using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace ComunicacaoChecker;

internal sealed partial class Diagnostics
{
    private static readonly IPAddress PublicAddress = IPAddress.Parse("1.1.1.1");
    private static readonly IPAddress SecondPublicAddress = IPAddress.Parse("8.8.8.8");
    private const string InternetCheck = "https://www.gstatic.com/generate_204";
    private const string ExternalHost = "www.google.com";

    /// <summary>Resolve o serviço externo de referência (IPv4 preferido). Nulo se o DNS falhar ou demorar mais de 6 s.</summary>
    private static async Task<IPAddress?> ResolveExternal(string host, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(6));
        try
        {
            var addresses = await System.Net.Dns.GetHostAddressesAsync(host, timeout.Token);
            return addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? addresses.FirstOrDefault();
        }
        catch (SocketException) { return null; }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return null; }
    }

    public static string? PingHost(string value)
    {
        var candidate = value.Trim();
        if (Target.ValidHost(candidate)) return candidate;
        return !candidate.Any(char.IsControl) && Uri.TryCreate(candidate, UriKind.Absolute, out var url) &&
            url.Scheme is "http" or "https" && url.UserInfo.Length == 0 && Target.ValidHost(url.IdnHost.Trim('[', ']'))
            ? url.IdnHost.Trim('[', ']') : null;
    }

    public async Task ManualPing(string host, Action<Step> add, CancellationToken token)
    {
        var address = await ResolveDestination(host, add, token);
        if (address is not null) add((await PingAddress("Ping", address, token)).Step);
    }

    public async Task InternetPing(Action<Step> add, CancellationToken token)
    {
        var gateway = await FindGateway(PublicAddress, token);
        add(gateway is null
            ? new Step("Gateway IPv4 local", "Inconclusivo", "Nenhum gateway identificado na rota IPv4 de referência.")
            : (await PingAddress("Gateway IPv4 local", gateway, token)).Step);
        // Serviço externo de referência (pedido do usuário): em vez do loopback 127.0.0.1, o teste começa pela internet.
        var external = await ResolveExternal(ExternalHost, token);
        add(external is null
            ? new Step($"Internet · {ExternalHost}", "Falha", $"Não foi possível resolver {ExternalHost} pelo DNS da máquina.")
            : (await PingAddress($"Internet · {ExternalHost}", external, token)).Step);
        add((await PingAddress("Internet · 1.1.1.1", PublicAddress, token)).Step);
        add((await PingAddress("Internet · 8.8.8.8", SecondPublicAddress, token)).Step);
        var check = await commands.Run(Commands.SystemExe("curl.exe"),
            ["--disable", "--proto", "=https", "--silent", "--show-error", "--output", "NUL", "--connect-timeout", "4",
             "--max-time", "8", "--write-out", "CC_HTTP=%{http_code};%{time_total}\n", "--url", InternetCheck], 10, token);
        var web = WebResponse(check);
        add(web with { Name = "Internet · HTTPS", Summary = check.Ok && HttpCode(HttpMetrics().Match(check.Output)) == 204
            ? "Acesso HTTPS confirmado. O endereço de referência respondeu HTTP 204." : web.Summary });
    }

    public async Task TraceRoute(string host, Action<Step> add, CancellationToken token)
    {
        var destination = await ResolveDestination(host, add, token);
        if (destination is null) return;
        var local = await PingAddress("Computador (loopback)",
            destination.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Loopback : IPAddress.Loopback, token);
        add(local.Step);
        var gatewayAddress = await FindGateway(destination, token);
        (Step Step, double? Median)? gateway = gatewayAddress is null ? null : await PingAddress("Gateway local", gatewayAddress, token);
        if (gateway is { } measuredGateway) add(measuredGateway.Step);
        var result = await commands.Run(Commands.SystemExe("tracert.exe"),
            ["-d", "-h", "25", "-w", "700", destination.AddressFamily == AddressFamily.InterNetworkV6 ? "-6" : "-4",
             destination.ToString()], 63, token);
        var hops = ReadTrace(result.Output);
        var reached = hops.Any(h => h.Address is not null && SameAddress(h.Address, destination));
        var status = result.Interrupted ?? (!result.Ok ? "Falha" : reached ? "Concluído" : "Inconclusivo");
        add(new("Tracert", status, $"{hops.Count} salto(s) registrados. " +
            (reached ? "Destino respondeu ao ICMP." : "Sem resposta ICMP do destino no rastreamento."), result.Details));
        if (result.Interrupted != "Cancelado") add(AnalyzeTrace(hops, destination, gatewayAddress, local.Median, gateway?.Median));
    }

    private static async Task<IPAddress?> ResolveDestination(string host, Action<Step> add, CancellationToken token)
    {
        if (!Target.ValidHost(host))
        {
            add(new("Destino", "Inválido", "Informe um host ou IP válido."));
            return null;
        }
        if (IPAddress.TryParse(host, out var literal))
        {
            add(new("Destino", "Selecionado", literal.ToString()));
            return literal;
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(6));
        try
        {
            var addresses = await System.Net.Dns.GetHostAddressesAsync(host, timeout.Token);
            var address = addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? addresses.FirstOrDefault();
            add(address is null
                ? new Step("DNS", "Inconclusivo", $"Sem endereço IP para {host}.")
                : new Step("DNS", "Concluído", $"{host} → {address}"));
            return address;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            add(new("DNS", "Tempo esgotado", $"A resolução de {host} excedeu 6 s."));
            return null;
        }
        catch (SocketException ex)
        {
            add(new("DNS", "Falha de DNS", $"Não foi possível resolver {host}.", ex.SocketErrorCode.ToString()));
            return null;
        }
    }

    private async Task<IPAddress?> FindGateway(IPAddress destination, CancellationToken token)
    {
        const string script = """
            Find-NetRoute -RemoteIPAddress $env:CC_PAYLOAD | Where-Object NextHop | ForEach-Object {
                if ($_.NextHop -like 'fe80:*' -and $_.NextHop -notlike '*%*') { "$($_.NextHop)%$($_.InterfaceIndex)" }
                else { $_.NextHop }
            }
            """;
        var route = await commands.Shell(script, "route", destination.ToString(), 5, token);
        return route.Output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(line => IPAddress.TryParse(line, out var ip) ? ip : null)
            .FirstOrDefault(ip => ip is not null && !ip.Equals(IPAddress.Any) && !ip.Equals(IPAddress.IPv6Any));
    }

    private static async Task<(Step Step, double? Median)> PingAddress(string label, IPAddress address, CancellationToken token)
    {
        using var ping = new Ping();
        const int count = 4;
        var times = new List<double>(count);
        var results = new List<string>(count);
        for (var sample = 1; sample <= count; sample++)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var reply = await ping.SendPingAsync(address, TimeSpan.FromMilliseconds(1000), cancellationToken: token);
                if (reply.Status == IPStatus.Success) times.Add(reply.RoundtripTime);
                results.Add(reply.Status == IPStatus.Success ? $"{sample}. {reply.RoundtripTime} ms" : $"{sample}. {reply.Status}");
            }
            catch (PingException ex)
            {
                results.Add($"{sample}. {ex.InnerException?.Message ?? ex.Message}");
            }
            if (sample < count) await Task.Delay(180, token);
        }
        var median = times.Count > 0 ? Median(times) : (double?)null;
        var loss = (count - times.Count) * 100 / count;
        var summary = $"{address} · {times.Count}/{count} respostas · {loss}% de perda" +
            (median is null ? " · sem resposta ICMP." : $" · RTT mín./mediana/máx. {times.Min():0.#}/{median:0.#}/{times.Max():0.#} ms.");
        return (new Step(label, loss == 0 ? "Concluído" : loss == 100 ? "Sem resposta ICMP" : "Perda parcial",
            summary, string.Join(Environment.NewLine, results)), times.Count >= 2 ? median : null);
    }

    internal sealed record Hop(int Number, IPAddress? Address, double? Rtt);

    internal static List<Hop> ReadTrace(string output)
    {
        var hops = new List<Hop>();
        foreach (var line in output.Split('\n'))
        {
            var row = TraceRow().Match(line.TrimEnd('\r'));
            if (!row.Success) continue;
            var times = TraceTime().Matches(row.Groups["probes"].Value)
                .Select(m => double.Parse(m.Groups["ms"].Value.Replace(',', '.'), CultureInfo.InvariantCulture)).ToList();
            var ip = IPAddress.TryParse(row.Groups["address"].Value, out var address) ? address : null;
            hops.Add(new Hop(int.Parse(row.Groups["hop"].Value, CultureInfo.InvariantCulture), ip,
                times.Count >= 2 ? Median(times) : null));
        }
        return hops;
    }

    internal static Step AnalyzeTrace(IReadOnlyList<Hop> hops, IPAddress destination, IPAddress? gateway,
        double? loopback, double? gatewayPing)
    {
        const double jump = 30;
        const string caveat = "RTT é medido de ida e volta. Asteriscos ou picos isolados podem indicar limitação de ICMP. O teste não identifica por si só o equipamento responsável.";
        Step Result(string status, string summary) => new("Análise de lentidão", status, summary, caveat);
        if (loopback >= 10)
            return Result("Atenção", $"Possível lentidão na máquina local: loopback com mediana de {loopback:0.#} ms.");

        var observed = hops.Where(h => h.Rtt is not null && h.Address is not null).ToArray();
        var end = observed.LastOrDefault(h => SameAddress(h.Address!, destination));
        if (end is null)
            return Result("Inconclusivo", "O destino não forneceu amostras ICMP suficientes para localizar a lentidão de ponta a ponta.");

        var first = observed[0];
        if (first.Number == 1 && gateway is not null && SameAddress(first.Address!, gateway) &&
            first.Rtt >= 15 && gatewayPing >= 15 && end.Number > 1 && end.Rtt >= first.Rtt - 5)
            return Result("Atenção", $"A latência já aparece no gateway local ({gateway}), com mediana de {first.Rtt:0.#} ms no salto 1 e {gatewayPing:0.#} ms no ping. Indício no trecho entre a máquina e o roteador local.");

        for (var i = 1; i < observed.Length; i++)
        {
            var before = observed[i - 1];
            var after = observed[i];
            if (after.Rtt - before.Rtt < jump || observed.Skip(i + 1).Any(h => h.Rtt < before.Rtt + jump - 5)) continue;
            var segment = SameAddress(after.Address!, destination) ? "Trecho final, próximo ao servidor"
                : "Trecho intermediário da rede";
            return Result("Atenção", $"{segment}: aumento sustentado entre os saltos {before.Number} e {after.Number} " +
                $"({before.Rtt:0.#} → {after.Rtt:0.#} ms).");
        }
        if (end.Rtt >= 100)
            return Result("Atenção", $"RTT elevado no destino ({end.Rtt:0.#} ms). A rota medida não localiza um trecho específico.");
        if (first.Number != end.Number && first.Rtt >= jump && observed.All(h => h.Rtt >= first.Rtt - 5))
            return Result("Atenção", $"A latência já aparece no primeiro salto com amostras ({first.Number}, {first.Rtt:0.#} ms). A medição não separa a rede local do trecho até esse salto.");
        return Result("Concluído", $"Sem aumento sustentado relevante nos saltos medidos. Mediana no destino: {end.Rtt:0.#} ms.");
    }

    private static bool SameAddress(IPAddress a, IPAddress b) => a.GetAddressBytes().SequenceEqual(b.GetAddressBytes());

    private static double Median(List<double> values)
    {
        values.Sort();
        return (values[(values.Count - 1) / 2] + values[values.Count / 2]) / 2;
    }

    [GeneratedRegex(@"^\s*(?<hop>\d{1,2})\s+(?<probes>(?:(?:<?\s*\d+(?:[.,]\d+)?\s*ms|\*)\s+){3})(?<address>[a-f0-9:.%]+)?", RegexOptions.IgnoreCase)]
    private static partial Regex TraceRow();

    [GeneratedRegex(@"(?<ms>\d+(?:[.,]\d+)?)\s*ms", RegexOptions.IgnoreCase)]
    private static partial Regex TraceTime();
}
