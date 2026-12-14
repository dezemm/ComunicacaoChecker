using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace ComunicacaoChecker;

internal sealed record CommandResult(int? Exit, string Output, string Error, string? Interrupted = null)
{
    public bool Ok => Exit == 0 && Interrupted is null;
    public string Details => string.Join(Environment.NewLine, new[] { Output.Trim(), Error.Trim() }.Where(s => s.Length != 0));
}

internal sealed class Commands
{
    public static string SystemExe(string name) => Path.Combine(Environment.SystemDirectory, name);

    public async Task<CommandResult> Shell(string script, string operation, string payload, int seconds, CancellationToken token = default)
    {
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(
            "[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false); $ErrorActionPreference='Stop'; " +
            "$ProgressPreference='SilentlyContinue'; $WarningPreference='SilentlyContinue'; " +
            "try { & { " + script + " } } catch { [Console]::Error.WriteLine($_.Exception.Message); " +
            "if ($_.Exception -is [System.Management.Automation.CommandNotFoundException]) { exit 127 }; exit 1 }"));
        var result = await Run(SystemExe(@"WindowsPowerShell\v1.0\powershell.exe"),
            ["-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand", encoded], seconds, token,
            new Dictionary<string, string>
            {
                ["CC_OPERATION"] = operation, ["CC_PAYLOAD"] = payload,
                ["PSModulePath"] = SystemExe(@"WindowsPowerShell\v1.0\Modules")
            });
        return result.Exit == 127 ? result with { Interrupted = "Comando indisponível" } : result;
    }

    public async Task<CommandResult> Run(string exe, string[] args, int seconds, CancellationToken token = default,
        Dictionary<string, string>? environment = null)
    {
        if (token.IsCancellationRequested) return new(null, "", "", "Cancelado");
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(exe)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = CommandEncoding(exe),
                StandardErrorEncoding = Path.GetFileName(exe).Equals("tracert.exe", StringComparison.OrdinalIgnoreCase)
                    ? CommandEncoding(exe) : Encoding.UTF8
            }
        };
        foreach (var arg in args) process.StartInfo.ArgumentList.Add(arg);
        if (environment is not null)
            foreach (var pair in environment) process.StartInfo.Environment[pair.Key] = pair.Value;
        try { process.Start(); }
        catch (Win32Exception ex)
        {
            return new(null, "", ex.Message, ex.NativeErrorCode is 2 or 3 ? "Comando indisponível" : "Falha ao iniciar");
        }
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
        string? interrupted = null;
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            await Task.WhenAll(output, error).WaitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            interrupted = token.IsCancellationRequested ? "Cancelado" : "Tempo esgotado";
            try { process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            catch (Win32Exception) { }
        }
        return new(interrupted is null ? process.ExitCode : null,
            output.IsCompletedSuccessfully ? output.Result : "",
            error.IsCompletedSuccessfully ? error.Result : "", interrupted);
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetOEMCP();

    private static Encoding CommandEncoding(string exe) => Path.GetFileName(exe).ToLowerInvariant() switch
    {
        "netsh.exe" or "ipconfig.exe" or "shutdown.exe" or "tracert.exe" => Encoding.GetEncoding((int)GetOEMCP()),
        _ => Encoding.UTF8
    };
}

internal sealed partial class Diagnostics(Commands commands)
{
    private const string Probe = """
        $p = ConvertFrom-Json -InputObject $env:CC_PAYLOAD
        switch ($env:CC_OPERATION) {
            'dns' {
                $answers = if ($p.server) { Resolve-DnsName -Name $p.host -Server $p.server -DnsOnly }
                           else { Resolve-DnsName -Name $p.host }
                $answers | Where-Object IPAddress | Select-Object -ExpandProperty IPAddress -Unique
            }
            'tcp' {
                $test = Test-NetConnection -ComputerName $p.host -Port $p.port
                if ($test.TcpTestSucceeded -is [bool]) { "TcpTestSucceeded=$($test.TcpTestSucceeded)" }
                if ($test.RemoteAddress) { "RemoteAddress=$($test.RemoteAddress)" }
            }
        }
        """;

    public async Task Test(Target target, Action<Step> add, CancellationToken token)
    {
        try { target.Validate(); }
        catch (InvalidDataException ex) { add(new("Cadastro", "Inválido", ex.Message)); return; }
        if (!target.Configured) { add(new("Cadastro", "Aguardando configuração", "Preencha host e porta em integracoes.json.")); return; }
        var dns = await Dns(target.Host!, null, token);
        add(dns);
        if (token.IsCancellationRequested) return;
        var tcp = await TcpTo(target, token);
        add(tcp);
        if (token.IsCancellationRequested) return;
        if (string.IsNullOrWhiteSpace(target.Url))
        {
            if (target.Id != "tef" && !target.Id.StartsWith(Catalog.TrnTerminalPrefix, StringComparison.Ordinal))
                add(new("HTTPS", "Não se aplica", "Sem URL HTTPS cadastrada."));
            return;
        }
        var scheme = new Uri(target.Url).Scheme;
        var secure = scheme == Uri.UriSchemeHttps;
        var curl = await commands.Run(Commands.SystemExe("curl.exe"),
            ["--disable", "--globoff", "--proto", $"={scheme}", "--verbose", "--request", "GET", "--output", "NUL",
             "--connect-timeout", "8", "--max-time", "15", "--no-progress-meter", "--write-out", "CC_HTTP=%{http_code};%{time_total}\n",
             .. (secure ? Array.Empty<string>() : ["--noproxy", "*"]),
             "--url", target.Url], 18, token);
        add(WebResponse(curl, secure));
        if (token.IsCancellationRequested) return;
        var code = HttpCode(HttpMetrics().Match(curl.Output));
        if ((dns.Status is "Concluído" or "Não se aplica") && tcp.Status == "Concluído" &&
            curl.Ok && code is >= 100 and < 400) return;
        add(new("Reteste do host", "Iniciado", "DNS e TCP apenas para o destino selecionado, sem consultar a URL."));
        var hostDns = await Dns(target.Host!, null, token);
        add(hostDns with { Name = "DNS (somente host)" });
        if (token.IsCancellationRequested) return;
        var hostTcp = await TcpTo(target, token);
        add(hostTcp with { Name = "TCP (somente host)" });
    }

    private async Task<Step> TcpTo(Target target, CancellationToken token) =>
        Tcp(await commands.Shell(Probe, "tcp", Payload(target.Host!, target.Porta!.Value), 30, token));

    public async Task<Step> Dns(string host, string? server, CancellationToken token = default)
    {
        var label = server is null ? "DNS" : $"DNS {server}";
        if (IPAddress.TryParse(host, out _)) return new(label, "Não se aplica", "O destino foi cadastrado como IP.");
        if (!Target.ValidHost(host)) return new(label, "Inválido", "Informe um host válido.");
        var result = await commands.Shell(Probe, "dns", Payload(host, server: server), 15, token);
        var ips = result.Output.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Where(value => IPAddress.TryParse(value, out _)).Distinct().ToArray();
        var details = string.Join(Environment.NewLine, ips.Append(CleanCommandError(result.Error)).Where(s => s.Length != 0));
        if (result.Interrupted is not null) return new(label, result.Interrupted, "Consulta DNS interrompida.", details);
        if (!result.Ok)
        {
            var summary = details.Contains("DNS name does not exist", StringComparison.OrdinalIgnoreCase)
                ? "O nome consultado não existe no DNS." : "A consulta DNS retornou erro.";
            return new(label, "Falha de DNS", summary, details);
        }
        return ips.Length > 0 ? new(label, "Concluído", string.Join(", ", ips), details)
            : new(label, "Inconclusivo", "A consulta terminou sem endereços IP.", details);
    }

    private static string Payload(string host, int? port = null, string? server = null) =>
        System.Text.Json.JsonSerializer.Serialize(new { host, port, server });

    public static Step Tcp(CommandResult result)
    {
        var lines = result.Output.Split('\n', StringSplitOptions.TrimEntries);
        var evidence = lines.Where(line => line is "TcpTestSucceeded=True" or "TcpTestSucceeded=False" ||
            line.StartsWith("RemoteAddress=", StringComparison.Ordinal) && IPAddress.TryParse(line[14..], out _));
        var details = string.Join(Environment.NewLine, evidence.Append(CleanCommandError(result.Error)).Where(s => s.Length != 0));
        if (result.Interrupted is not null) return new("TCP", result.Interrupted, "Teste TCP interrompido.", details);
        if (!result.Ok) return new("TCP", "Erro de comando", "Test-NetConnection terminou com erro.", details);
        if (lines.Contains("TcpTestSucceeded=True") && !lines.Contains("TcpTestSucceeded=False"))
            return new("TCP", "Concluído", "Conexão TCP estabelecida.", details);
        if (lines.Contains("TcpTestSucceeded=False") && !lines.Contains("TcpTestSucceeded=True"))
            return new("TCP", "Falha de TCP", "A conexão TCP não foi estabelecida.", details);
        return new("TCP", "Inconclusivo", "Sem resultado válido em TcpTestSucceeded.", details);
    }

    public static Step WebResponse(CommandResult result, bool secure = true)
    {
        var protocol = secure ? "HTTPS" : "HTTP";
        var metrics = HttpMetrics().Match(result.Output);
        var code = HttpCode(metrics);
        var duration = metrics.Success && double.TryParse(metrics.Groups[2].Value, CultureInfo.InvariantCulture, out var seconds)
            ? $" · {seconds.ToString("0.000", CultureInfo.GetCultureInfo("pt-BR"))} s" : "";
        var tls = secure ? result.Error.Split('\n').Select(line => Negotiated().Match(line)).FirstOrDefault(match => match.Success) : null;
        var tlsText = tls is { Success: true } ? $" · {tls.Groups[1].Value} negociado" : "";
        var client = secure && ClientCertificate().IsMatch(result.Error) ? " · O servidor exigiu certificado de cliente" : "";
        var evidence = result.Error.Split('\n', StringSplitOptions.TrimEntries)
            .Where(line => HttpStatus().IsMatch(line)).Select(line => HttpStatus().Match(line).Value);
        var details = string.Join(Environment.NewLine, evidence.Append(metrics.Success ? metrics.Value.Trim() : "")
            .Append(result.Exit is int exit ? $"Código de saída curl: {exit}" : "")
            .Append(tlsText.TrimStart(' ', '·')).Append(client.TrimStart(' ', '·'))
            .Append(CurlEvidence(result.Error)).Where(s => s.Length != 0));
        if (code is >= 100 and <= 599)
            return new(protocol, "Resposta HTTP", $"O servidor respondeu HTTP {code}{duration}{tlsText}{client}" +
                (result.Ok ? "." : " · Transferência incompleta."), details);
        var status = result.Interrupted ?? result.Exit switch
        {
            5 or 6 => "Falha de DNS", 7 => "Falha de TCP", 28 => "Tempo esgotado",
            35 or 51 or 53 or 54 or 58 or 59 or 60 or 66 or 77 or 80 or 82 or 83 or 90 or 91 or 98 when secure => "Falha de TLS",
            0 => "Inconclusivo", _ => $"Falha de {protocol}"
        };
        return new(protocol, status, $"{status} antes de obter uma resposta HTTP válida{duration}{tlsText}{client}.", details);
    }

    private static int HttpCode(Match metrics) =>
        metrics.Success ? int.Parse(metrics.Groups[1].Value, CultureInfo.InvariantCulture) : 0;

    private static string CurlEvidence(string error)
    {
        // Keep only diagnostics emitted by curl, without request/response headers,
        // proxy addresses, cookies, URL paths or server-controlled reason text.
        var evidence = new List<string>();
        foreach (var phrase in new[] { "Could not resolve host", "Could not resolve proxy", "Connection refused",
            "Connection timed out", "Operation timed out", "SSL certificate problem", "certificate verify failed",
            "SEC_E_UNTRUSTED_ROOT", "SEC_E_ALGORITHM_MISMATCH", "SEC_E_WRONG_PRINCIPAL", "SEC_E_ILLEGAL_MESSAGE",
            "CRYPT_E_NO_REVOCATION_CHECK", "SEC_E_CERT_EXPIRED", "Failed to connect" })
            if (error.Split('\n').Any(line => (line.StartsWith("* ") || line.StartsWith("curl: (")) &&
                line.Contains(phrase, StringComparison.OrdinalIgnoreCase))) evidence.Add(phrase);
        return string.Join(Environment.NewLine, evidence);
    }

    private static string CleanCommandError(string text)
    {
        var first = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        return Secret().IsMatch(first) ? "[detalhe sensível ocultado]" : first[..Math.Min(350, first.Length)];
    }

    [GeneratedRegex(@"(?im)^CC_HTTP=(\d{3});(\d+(?:\.\d+)?)\s*$")]
    private static partial Regex HttpMetrics();
    [GeneratedRegex(@"^< HTTP/\d(?:\.\d)? [1-5]\d\d\b")]
    private static partial Regex HttpStatus();
    [GeneratedRegex(@"^\* SSL connection using (TLSv1(?:\.[0-3])?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Negotiated();
    [GeneratedRegex(@"(?im)^(?:\* |curl: \(\d+\) ).*(?:alert certificate required|server requires a client certificate)")]
    private static partial Regex ClientCertificate();
    [GeneratedRegex(@"(?i)credential|senha|password|secret|token|cookie|authorization|https?://|\b(bearer|transaction|transa[cç][aã]o)\b")]
    private static partial Regex Secret();
}
