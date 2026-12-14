using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Text.Json;

namespace ComunicacaoChecker;

internal static class Program
{
    private static string UserSid => WindowsIdentity.GetCurrent().User!.Value;
    /// <summary>
    /// Modo portátil: histórico e pontos de restauração ficam na pasta "Dados", ao lado do executável (pendrive ou pasta do
    /// suporte), sem gravar nada no perfil do usuário. Se essa pasta não aceitar gravação, usa %LOCALAPPDATA%\ComunicacaoChecker.
    /// Só a janela principal decide o caminho; o processo administrativo grava pelo canal local (WorkerStore).
    /// </summary>
    private static string StatePath => statePath ??= ResolveStatePath();
    private static string? statePath;
    public static string CatalogPath => Path.Combine(AppContext.BaseDirectory, "integracoes.json");

    private static string ResolveStatePath()
    {
        var portable = Path.Combine(AppContext.BaseDirectory, "Dados");
        var created = !Directory.Exists(portable);
        try
        {
            Directory.CreateDirectory(portable);
            var probe = Path.Combine(portable, $".gravacao-{Guid.NewGuid():N}.tmp");
            File.WriteAllBytes(probe, []);
            File.Delete(probe);
            return portable;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            try { if (created && Directory.Exists(portable)) Directory.Delete(portable); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ComunicacaoChecker");
        }
    }
    internal static bool IsAdmin => new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    [STAThread]
    private static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("pt-BR");
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var commands = new Commands();
        var diagnostics = new Diagnostics(commands);
        var machine = new WindowsMachine(commands, diagnostics);
        if (args is ["--worker", var lease, var parent, var request])
        {
            if (!IsAdmin || !Guid.TryParseExact(lease, "N", out _) || !uint.TryParse(parent, out var parentId)) return 4;
            try
            {
                var action = JsonSerializer.Deserialize<MachineRequest>(Convert.FromBase64String(request), Store.Json)!;
                if (action.Action is not ("express" or "restore" or "public-dns" or "resume" or "flush" or "winsock" or "ip" or "tls"))
                    return 5;
                using var gate = new Mutex(false, @"Global\ComunicacaoChecker.Machine");
                bool owns;
                try { owns = gate.WaitOne(0); }
                catch (AbandonedMutexException) { owns = true; }
                if (!owns) return 3;
                try
                {
                    using var pipe = new NamedPipeClientStream(".", "ComunicacaoChecker-" + lease, PipeDirection.InOut,
                        PipeOptions.None, TokenImpersonationLevel.Identification);
                    pipe.Connect(8000);
                    if (!WorkerStore.GetNamedPipeServerProcessId(pipe.SafePipeHandle, out var server) || server != parentId) return 4;
                    using var store = new WorkerStore(pipe);
                    new Workflow(store, machine).Execute(action).GetAwaiter().GetResult();
                }
                finally { gate.ReleaseMutex(); }
                return 0;
            }
            catch { return 5; }
        }
        if (args is ["--validar", var output]) return Validation.Run(output, commands, diagnostics, machine);
        if (args is ["--testar-publicos", var results]) return Validation.PublicTargets(results, diagnostics).GetAwaiter().GetResult();
        if (args is ["--testar-publicos", var targetedResults, var targetId])
            return Validation.PublicTargets(targetedResults, diagnostics, targetId).GetAwaiter().GetResult();

        using var session = new Mutex(true, @"Global\ComunicacaoChecker.UI." + UserSid, out var created);
        if (!created) return 2;
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(new Store(StatePath), commands, diagnostics, machine));
        return 0;
    }

    public static async Task<string?> Elevated(MachineRequest request, Store store)
    {
        var lease = Guid.NewGuid().ToString("N");
        using var pipe = WorkerStore.Listen("ComunicacaoChecker-" + lease, UserSid);
        var encoded = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(request, Store.Json));
        var start = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = true, Verb = IsAdmin ? "" : "runas",
            WorkingDirectory = AppContext.BaseDirectory,
            Arguments = $"--worker {lease} {Environment.ProcessId} {encoded}"
        };
        try
        {
            using var process = await Task.Run(() => Process.Start(start));
            if (process is null) return "O processo de administração não foi iniciado.";
            var finished = process.WaitForExitAsync();
            using var connectionTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var connection = pipe.WaitForConnectionAsync(connectionTimeout.Token);
            if (await Task.WhenAny(connection, finished) == connection && !connection.IsCanceled)
            {
                await connection;
                if (!WorkerStore.GetNamedPipeClientProcessId(pipe.SafePipeHandle, out var client) || client != process.Id)
                    return "O processo administrativo não pôde ser identificado.";
                await Task.Run(() =>
                {
                    using var endpoint = new WorkerStore(pipe);
                    endpoint.Serve(store);
                });
            }
            else
            {
                connectionTimeout.Cancel();
                try { await connection; } catch (OperationCanceledException) { }
            }
            await finished;
            return process.ExitCode switch
            {
                0 => null, 3 => "Outra alteração de rede está em execução.",
                4 => "Não foi possível autenticar a sessão de administração local.",
                _ => "A rotina administrativa falhou. Verifique o histórico e o ponto de restauração."
            };
        }
        catch (Win32Exception ex) { return ex.NativeErrorCode == 1223 ? "Autorização do Windows cancelada." : ex.Message; }
    }
}
