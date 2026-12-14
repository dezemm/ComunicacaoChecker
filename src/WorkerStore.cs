using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace ComunicacaoChecker;

internal sealed class WorkerStore(PipeStream pipe) : IOperationStore, IDisposable
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web);
    private readonly StreamReader reader = new(pipe, Encoding.UTF8, leaveOpen: true);
    private readonly StreamWriter writer = new(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };

    private sealed record Request(string Action, JsonElement Body);
    private sealed record Response(JsonElement Body, string? Error);

    public State Read() => Call<State>("read", null)!;
    public void Save(State state) => Call<object>("save", state);
    public Point? LoadPoint(Guid? id) => Call<Point>("load-point", id);
    public void SavePoint(Point point) => Call<object>("save-point", point);

    private T? Call<T>(string action, object? body)
    {
        writer.WriteLine(JsonSerializer.Serialize(new Request(action, JsonSerializer.SerializeToElement(body, Wire)), Wire));
        var line = reader.ReadLine() ?? throw new IOException("A sessão do aplicativo foi encerrada.");
        var response = JsonSerializer.Deserialize<Response>(line, Wire)!;
        if (response.Error is not null) throw new IOException(response.Error);
        return response.Body.Deserialize<T>(Wire);
    }
    public void Serve(Store store)
    {
        while (reader.ReadLine() is { } line)
        {
            var request = JsonSerializer.Deserialize<Request>(line, Wire)!;
            object? body = null;
            string? error = null;
            try
            {
                switch (request.Action)
                {
                    case "read": body = store.Read(); break;
                    case "save": store.Save(request.Body.Deserialize<State>(Wire)!); break;
                    case "load-point": body = store.LoadPoint(request.Body.Deserialize<Guid?>(Wire)); break;
                    case "save-point": store.SavePoint(request.Body.Deserialize<Point>(Wire)!); break;
                    default: throw new InvalidDataException("Operação de armazenamento inválida.");
                }
            }
            catch (Exception ex) { error = ex.Message; }
            writer.WriteLine(JsonSerializer.Serialize(new Response(JsonSerializer.SerializeToElement(body, Wire), error), Wire));
        }
    }
    public void Dispose()
    {
        writer.Dispose();
        reader.Dispose();
    }

    public static NamedPipeServerStream Listen(string name, string sid)
    {
        var security = new PipeSecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(sid), PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            PipeAccessRights.ReadWrite, AccessControlType.Allow));
        return NamedPipeServerStreamAcl.Create(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous, 0, 0, security);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipeHandle, out uint processId);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipeHandle, out uint processId);
}
