using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RyzenPboStudio;

/// <summary>A refused or failed AI request. Code is part of the protocol; the message is English text for the client.</summary>
internal sealed class AiException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>
/// MCP control protocol: one JSON object per line over a local named pipe, see docs\ai-control.md.
/// Raise Version when an existing method, field or error code changes its meaning; additions keep it.
/// </summary>
internal static class AiProtocol
{
    public const int Version = 1;
    public const string PipeName = "RyzenPboStudio.Control";
    public const int MaxRequestBytes = 64 * 1024;

    public static readonly IReadOnlySet<string> Methods = new HashSet<string>
    {
        "get_status", "get_monitor", "get_tuning", "get_log", "get_test_result", "get_memory", "list_memory_presets", "export",
        "start_test", "stop_test", "start_measure", "start_htfmax",
        "apply_co", "apply_pbo", "apply_cs", "start_align", "limit_ccd", "save_profile", "load_profile", "set_startup", "set_options", "fill_memory",
    };

    /// <summary>Unknown fields are errors, so a misspelled parameter is never silently ignored.</summary>
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false) },
    };

    /// <summary>Reads the parameters of a request; a missing object counts as empty.</summary>
    public static T Parse<T>(JsonElement? args) where T : class
    {
        try
        {
            return (args is { ValueKind: not JsonValueKind.Null } a ? a.Deserialize<T>(Json) : JsonSerializer.Deserialize<T>("{}", Json))
                ?? throw new AiException("invalid_params", "Parameters must be a JSON object.");
        }
        catch (JsonException e)
        {
            throw new AiException("invalid_params", e.Message);
        }
    }
}

internal sealed record HelloParams(int Protocol, string? Client);
internal sealed record LogParams(long? After, int? Limit);
internal sealed record ResultParams(string? Id);
internal sealed record CoreCo(int? Core, int? Co);
internal sealed record CoParams(List<CoreCo>? Cores);
internal sealed record PboValues(int? Fmax, int? Ppt, int? Edc, int? Tdc, int? Scalar);
internal sealed record CsCell(string? Band, string? Temp, int? Value);
internal sealed record CsParams(List<CsCell>? Cells);
internal sealed record AlignParams(int? StartCo);
internal sealed record LimitParams(int? Ccd, int? Mhz, List<int>? Cores);
internal sealed record MemValue(string? Function, string? Value);
internal sealed record MemFillParams(int? Profile, string? Preset, string? Config, List<MemValue>? Values, bool? ConfirmHighVoltage);
internal sealed record ProfileParams(bool? Co, bool? Pbo, bool? Cs);
internal sealed record StartupParams(bool? ApplyPbo, bool? LimitCcds);
internal sealed record OptionParams(int? CoBackoffStep, bool? ConfirmExit, bool? CloseToTray, bool? HideAtStartup, bool? CheckUpdates);
internal sealed record ExportParams(string? What);
internal sealed record TestStep(string? Test, int? Rounds, int? Seconds);
internal sealed record TestParams(string? Mode, int? Seconds, int? Rounds, string? Scope, int? Ccd, List<int>? Cores,
                                  bool? AutoAdjust, List<TestStep>? Steps, List<string>? Tests);

/// <summary>Recent run-log lines by sequence number, so a client reads only what is new.</summary>
internal sealed class AiLogBuffer
{
    public const int Capacity = 2000;
    private readonly Queue<(long Seq, string Text)> _lines = new();
    private long _last;

    public void Add(string line)
    {
        lock (_lines)
        {
            _lines.Enqueue((++_last, line.Replace("\r\n", "\n").Trim('\n')));
            if (_lines.Count > Capacity) _lines.Dequeue();
        }
    }

    /// <summary>With after, the oldest lines behind it; without, the latest ones. Missed counts lines already dropped.</summary>
    public object Read(long? after, int? limit)
    {
        int take = Math.Clamp(limit ?? 100, 1, 500);
        lock (_lines)
        {
            var match = after is { } a ? _lines.Where(l => l.Seq > a).Take(take).ToList() : _lines.TakeLast(take).ToList();
            long first = _lines.Count > 0 ? _lines.Peek().Seq : 1;
            return new
            {
                lines = match.Select(l => new { seq = l.Seq, text = l.Text }).ToList(),
                next_after = match.Count > 0 ? match[^1].Seq : after ?? _last,
                last_seq = _last,
                missed = after is { } x ? Math.Max(0, first - 1 - Math.Max(0, x)) : 0,
            };
        }
    }
}
