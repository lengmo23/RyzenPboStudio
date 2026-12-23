using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;

namespace RyzenPboStudio;

internal interface IAiHost
{
    AiLevel AiLevel { get; }
    string AiAppVersion { get; }

    /// <summary>Runs one method of <see cref="AiProtocol.Methods"/>; an <see cref="AiException"/> becomes the error reply.</summary>
    Task<object> RunAiMethodAsync(string method, JsonElement? args);

    void OnAiClientsChanged(int count, string client, bool connected);
    void OnAiError(string message);
}

/// <summary>Serves the AI control protocol on a named pipe that only this user's processes on this PC can open.</summary>
internal sealed class AiPipeServer : IDisposable
{
    private const int MaxClients = 4;
    private static readonly TimeSpan HelloTimeout = TimeSpan.FromSeconds(10);

    private readonly IAiHost _host;
    private readonly string _pipeName;
    private readonly PipeSecurity _security;
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _slots = new(MaxClients);
    private int _clients;

    public AiPipeServer(IAiHost host, string pipeName = AiProtocol.PipeName, PipeSecurity? security = null)
    {
        _host = host;
        _pipeName = pipeName;
        _security = security ?? DefaultSecurity();
    }

    public void Start() => _ = Task.Run(AcceptAsync);

    public void Dispose() => _stop.Cancel();

    /// <summary>The program runs elevated and AI clients usually do not, so the user is named explicitly. Without the
    /// right to create instances, a non-elevated process cannot pose as this server.</summary>
    private static PipeSecurity DefaultSecurity()
    {
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null),
                                                  PipeAccessRights.FullControl, AccessControlType.Deny));
        security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User!, PipeAccessRights.ReadWrite, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
                                                  PipeAccessRights.FullControl, AccessControlType.Allow));
        return security;
    }

    private async Task AcceptAsync()
    {
        var ct = _stop.Token;
        var first = PipeOptions.FirstPipeInstance;   // Fails when another process already owns the name.
        try
        {
            while (true)
            {
                await _slots.WaitAsync(ct);
                var pipe = NamedPipeServerStreamAcl.Create(_pipeName, PipeDirection.InOut, MaxClients, PipeTransmissionMode.Byte,
                                                           PipeOptions.Asynchronous | first, 0, 0, _security);
                first = PipeOptions.None;
                try { await pipe.WaitForConnectionAsync(ct); }
                catch (IOException)   // The client left before the connection was complete.
                {
                    pipe.Dispose();
                    _slots.Release();
                    continue;
                }
                catch
                {
                    pipe.Dispose();
                    throw;
                }
                _ = ServeAsync(pipe, ct);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            _host.OnAiError(e.Message);
        }
    }

    private async Task ServeAsync(NamedPipeServerStream pipe, CancellationToken ct)
    {
        string? client = null;
        try
        {
            using (pipe)
            {
                var reader = new LineReader(pipe);
                using (var hello = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    hello.CancelAfter(HelloTimeout);
                    if (await reader.ReadAsync(hello.Token) is not { } line) return;
                    var (reply, name) = Hello(line);
                    await SendAsync(pipe, reply, ct);
                    if (name == null) return;
                    client = name;
                }
                _host.OnAiClientsChanged(Interlocked.Increment(ref _clients), client, true);
                while (await reader.ReadAsync(ct) is { } line)
                    await SendAsync(pipe, await HandleAsync(line, ct), ct);
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException) { }
        catch (Exception e)
        {
            _host.OnAiError(e.Message);
        }
        finally
        {
            if (client != null) _host.OnAiClientsChanged(Interlocked.Decrement(ref _clients), client, false);
            _slots.Release();
        }
    }

    /// <summary>Checks the first request; the name is null when the connection must be closed.</summary>
    private (object Reply, string? Client) Hello(string line)
    {
        JsonElement? id = null;
        try
        {
            var (requestId, method, args) = ParseRequest(line);
            id = requestId;
            if (method != "hello") throw new AiException("hello_required", "The first request must be hello.");
            var p = AiProtocol.Parse<HelloParams>(args);
            if (p.Protocol != AiProtocol.Version)
                throw new AiException("protocol_mismatch", $"The program speaks protocol {AiProtocol.Version}, the client {p.Protocol}. Update " +
                                      (p.Protocol < AiProtocol.Version ? "the MCP server." : "AMD Ryzen PBO Studio."));
            string name = new((p.Client ?? "").Where(c => !char.IsControl(c)).Take(64).ToArray());
            var result = new { protocol = AiProtocol.Version, app_version = _host.AiAppVersion, level = _host.AiLevel };
            return (new { id, ok = true, result }, name.Length > 0 ? name : "unnamed");
        }
        catch (AiException e)
        {
            return (Error(id, e.Code, e.Message), null);
        }
    }

    private async Task<object> HandleAsync(string line, CancellationToken ct)
    {
        JsonElement? id = null;
        try
        {
            var (requestId, method, args) = ParseRequest(line);
            id = requestId;
            if (!AiProtocol.Methods.TryGetValue(method, out var need)) throw new AiException("unknown_method", $"Unknown method \"{method}\".");
            RequireLevel(_host.AiLevel, need);
            // Closing the server drops the reply only; a hardware write that has begun still finishes.
            object result = await _host.RunAiMethodAsync(method, args).WaitAsync(ct);
            return new { id, ok = true, result };
        }
        catch (AiException e)
        {
            return Error(id, e.Code, e.Message);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            _host.OnAiError(e.Message);
            return Error(id, "internal_error", e.Message);
        }
    }

    public static void RequireLevel(AiLevel have, AiLevel need)
    {
        if (have < need)
            throw new AiException("not_allowed", $"AI control is set to \"{have.ToString().ToLowerInvariant()}\" in the program; this needs " +
                                  $"\"{need.ToString().ToLowerInvariant()}\". Only the user can change it, in Settings.");
    }

    private static object Error(JsonElement? id, string code, string message) => new { id, ok = false, error = new { code, message } };

    private static (JsonElement? Id, string Method, JsonElement? Args) ParseRequest(string line)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("method", out var method) || method.ValueKind != JsonValueKind.String)
                throw new AiException("invalid_request", "A request is an object with id, method and params.");
            return (root.TryGetProperty("id", out var id) ? id.Clone() : null, method.GetString()!,
                    root.TryGetProperty("params", out var args) ? args.Clone() : null);
        }
        catch (JsonException e)
        {
            throw new AiException("invalid_request", e.Message);
        }
    }

    private static async Task SendAsync(Stream pipe, object reply, CancellationToken ct)
    {
        byte[] line = JsonSerializer.SerializeToUtf8Bytes(reply, AiProtocol.Json);
        await pipe.WriteAsync(line.Append((byte)'\n').ToArray(), ct);
        await pipe.FlushAsync(ct);
    }

    /// <summary>Splits the stream into lines, refusing one longer than MaxRequestBytes.</summary>
    private sealed class LineReader(Stream stream)
    {
        private readonly byte[] _buffer = new byte[AiProtocol.MaxRequestBytes];
        private int _length;

        /// <summary>Next line without its line break, or null when the client has closed the connection.</summary>
        public async Task<string?> ReadAsync(CancellationToken ct)
        {
            int scanned = 0;
            while (true)
            {
                int end = Array.IndexOf(_buffer, (byte)'\n', scanned, _length - scanned);
                if (end >= 0)
                {
                    string line = Encoding.UTF8.GetString(_buffer, 0, end).TrimEnd('\r');
                    _length -= end + 1;
                    Buffer.BlockCopy(_buffer, end + 1, _buffer, 0, _length);
                    return line;
                }
                scanned = _length;
                if (_length == _buffer.Length) throw new IOException("Request too long.");
                int read = await stream.ReadAsync(_buffer.AsMemory(_length), ct);
                if (read == 0) return null;
                _length += read;
            }
        }
    }
}
