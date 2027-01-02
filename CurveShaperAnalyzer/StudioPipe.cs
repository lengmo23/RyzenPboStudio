using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Text.Json;

namespace RyzenPboStudio.CurveShaper;

// Version 1 of docs/ai-control.md. Only one request is outstanding. The client
// is deliberately closed over five read-only operations, with no raw command UI.
internal sealed class StudioPipe(string pipeName = "RyzenPboStudio.Control") : ICurveSource
{
    private NamedPipeClientStream? _pipe;
    private StreamReader? _reader;
    private int _id;
    private string? _cpu;
    public string Hint => "请打开 PBO Studio 主窗口并检查「设置 → MCP 控制」，或使用离线试算";

    public void Disconnect()
    {
        _pipe?.Dispose();
        _pipe = null;
        _reader = null;
        _cpu = null;
    }
    public void Dispose() => Disconnect();

    private async Task EnsureAsync(CancellationToken token)
    {
        if (_pipe?.IsConnected == true) return;
        Disconnect();
        _pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut,
            PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        await _pipe.ConnectAsync(1200, token);
        _reader = new StreamReader(_pipe, new UTF8Encoding(false, true), false, 4096, true);
        var reply = await Query("hello", token);
        if (reply.GetProperty("protocol").GetInt32() != 1) throw new InvalidDataException("Studio 协议版本不匹配");
        _cpu = (await Query("get_status", token)).GetProperty("cpu").GetProperty("name").GetString();
    }

    private async Task<JsonElement> Query(string method, CancellationToken token)
    {
        var id = ++_id;
        var line = method switch
        {
            "hello" => JsonSerializer.Serialize(new { id, method, @params = new { protocol = 1, client = "Curve Shaper Analyzer" } }),
            "get_status" or "get_monitor" or "get_tuning" or "get_test_result" => JsonSerializer.Serialize(new { id, method }),
            _ => throw new InvalidOperationException()
        };
        await _pipe!.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"), token);
        string response = await _reader!.ReadLineAsync(token) ?? throw new EndOfStreamException();
        using var doc = JsonDocument.Parse(response);
        var root = doc.RootElement;
        if (root.GetProperty("id").GetInt32() != id) throw new InvalidDataException("Studio 响应序号不匹配");
        if (!root.GetProperty("ok").GetBoolean())
        {
            var code = root.GetProperty("error").GetProperty("code").GetString();
            if (method == "get_test_result" && code is "not_found" or "unknown_method") return default;
            throw new InvalidDataException("Studio · " + code);
        }
        return root.GetProperty("result").Clone();
    }

    public async Task<CurveTuning> ReadTuningAsync(CancellationToken token)
    {
        await EnsureAsync(token);
        return ParseTuning(_cpu ?? "AMD Ryzen", await Query("get_tuning", token));
    }

    internal static CurveTuning ParseTuning(string name, JsonElement data)
    {
        var co = data.GetProperty("co").EnumerateArray().Where(p => p.GetProperty("enabled").GetBoolean())
            .ToDictionary(p => p.GetProperty("core").GetInt32(), p =>
                p.GetProperty("co").ValueKind == JsonValueKind.Number ? p.GetProperty("co").GetInt32() : (int?)null);
        var cs = data.GetProperty("curve_shaper");
        bool supported = cs.GetProperty("supported").GetBoolean();
        int[]? grid = null;
        if (supported && cs.GetProperty("readable").GetBoolean())
        {
            var values = new Dictionary<int, int>();
            foreach (var cell in cs.GetProperty("cells").EnumerateArray())
            {
                int i = Array.FindIndex(Axes.Bands, k => k.Equals(cell.GetProperty("band").GetString(), StringComparison.OrdinalIgnoreCase));
                int j = Array.FindIndex(Axes.Zones, k => k.Equals(cell.GetProperty("temp").GetString(), StringComparison.OrdinalIgnoreCase));
                if (i < 0 || j < 0 || !values.TryAdd(i * 3 + j, cell.GetProperty("value").GetInt32()))
                    throw new InvalidDataException("CS 数据重复或未知");
            }
            if (values.Count == 15) grid = Enumerable.Range(0, 15).Select(i => values[i]).ToArray();
        }
        return new(name, co, grid, supported, DateTime.Now);
    }

    public async Task<Sensors> ReadSensorsAsync(CancellationToken token)
    {
        if (_cpu is null) throw new IOException("Studio 尚未连接");
        var sensors = ParseSensors(await Query("get_monitor", token));
        return sensors with { Stress = ParseStage(await Query("get_test_result", token)) };
    }

    internal static StressStage? ParseStage(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("kind", out var kind) ||
            kind.GetString() != "test" || !root.TryGetProperty("test", out var t)) return null;
        static string? Field(JsonElement o, string key) =>
            o.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        var id = Field(t, "id");
        var outcome = Field(t, "outcome");
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(outcome) ||
            !t.TryGetProperty("started_at", out var time) || time.ValueKind != JsonValueKind.String ||
            !time.TryGetDateTime(out var start)) return null;
        int[]? scope;
        if (t.TryGetProperty("core_stats", out var stats) && stats.ValueKind == JsonValueKind.Object &&
            stats.TryGetProperty("cores", out var cores) && cores.ValueKind == JsonValueKind.Array && cores.GetArrayLength() > 0)
            scope = cores.EnumerateArray().Where(c => c.TryGetProperty("in_scope", out var inScope) &&
                inScope.ValueKind == JsonValueKind.True).Select(c => c.GetProperty("core").GetInt32()).ToArray();
        else if (t.TryGetProperty("scope_cores", out var list) && list.ValueKind == JsonValueKind.Array)
            scope = list.EnumerateArray().Select(c => c.GetInt32()).ToArray();
        else scope = Field(t, "scope") == "ALL" ? null : [];
        var events = t.TryGetProperty("events", out var ev) && ev.ValueKind == JsonValueKind.Array ? ev.GetArrayLength() : 0;
        DateTime? end = t.TryGetProperty("finished_at", out var finish) && finish.ValueKind == JsonValueKind.String &&
            finish.TryGetDateTime(out var stopped) ? stopped : null;
        return new(id, Field(t, "current_test") ?? "", start, outcome, scope, events, end);
    }

    internal static Sensors ParseSensors(JsonElement root)
    {
        static double? Number(JsonElement v) => v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out double d) && double.IsFinite(d) ? d : null;
        static double? Field(JsonElement p, string k) => p.TryGetProperty(k, out var v) ? Number(v) : null;
        var data = root.GetProperty("data");
        var temps = data.GetProperty("ccd_temp_c").EnumerateArray().Select(Number).ToArray();
        var rows = data.GetProperty("cores").EnumerateArray().Select(p =>
        {
            int ccd = p.GetProperty("ccd").GetInt32();
            var temp = temps.ElementAtOrDefault(ccd);
            return new Reading(p.GetProperty("core").GetInt32(), ccd, Field(p, "freq_mhz"), Field(p, "eff_freq_mhz"),
                Field(p, "core_vid"), temp ?? Field(data, "tctl_c"), temp.HasValue ? "CCD" : "Tctl",
                Load: Field(p, "load_percent"));
        }).ToArray();
        return new(data.GetProperty("time").GetDateTime(), root.GetProperty("stale").GetBoolean(), Field(data, "bclk_mhz"), rows);
    }
}
