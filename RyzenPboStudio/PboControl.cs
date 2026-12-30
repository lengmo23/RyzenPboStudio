namespace RyzenPboStudio;

/// <summary>A single fresh sample. Only the four restorable values go into the journal.</summary>
internal sealed record PboReading(PboValues Values, Dictionary<string, string> Status, string Detail = "")
{
    public PboSnapshot Snapshot => new()
    {
        Fmax = (uint?)Values.Fmax, Ppt = Values.Ppt, Edc = Values.Edc, Tdc = Values.Tdc,
    };

    public static PboReading Failed(string detail)
    {
        var empty = new PboValues(null, null, null, null, null);
        return new(empty, empty.Fields().ToDictionary(p => p.Key, _ => "read_failed"), detail);
    }

    public bool Complete => Status.All(p => p.Key == "scalar" || p.Value is "ok" or "unsupported");

    public void RequireProfile()
    {
        if (!Complete) throw new AiException("read_failed", $"Incomplete PBO reading ({Issues}). Nothing was saved.");
        if (!Snapshot.HasValues) throw new AiException("unsupported", "No restorable PBO limits are supported.");
    }

    public string Issues => string.Join(", ", Status.Where(p => p.Value is not ("ok" or "unsupported"))
                                                   .Select(p => $"{p.Key}={p.Value}"));
}

internal sealed record PboCheck(int Requested, int? Actual, string? Command, string Result);

internal sealed record PboResult(PboReading Live, Dictionary<string, PboCheck> Verification, bool Cppc, int Polls,
                                 string? FirstIssue)
{
    public bool Written => Verification.Values.Any(v => v.Command != null);
    public bool Verified => Cppc && Verification.Values.All(v => v.Result == "matched");
    public bool WroteLimits => Verification.Any(p => p.Key != "scalar" && p.Value.Command == "OK");
    public bool CanSave => WroteLimits && Verified && Live.Complete && Live.Snapshot.HasValues;

    public bool ChangedFrom(PboReading before)
    {
        var old = before.Values.Fields();
        return Verification.Any(p => p.Value.Command != null &&
            (p.Value.Actual is int actual ? actual != old[p.Key] : p.Value.Command == "OK"));
    }

    public object Response()
    {
        var failed = Verification.Where(p => p.Value.Result != "matched").Select(p => p.Key).ToList();
        if (!Cppc) failed.Add("cppc_max_perf_restore");
        return new { written = Written, verified = Verified, failed, pbo = Live.Values,
                     pbo_status = Live.Status, verification = Verification };
    }
}

internal static class PboControl
{
    public static Dictionary<string, int?> Fields(this PboValues v) => new()
    {
        ["fmax"] = v.Fmax, ["ppt"] = v.Ppt, ["edc"] = v.Edc, ["tdc"] = v.Tdc, ["scalar"] = v.Scalar,
    };

    private static long _nextReadWarning;

    public static PboReading Read() => Read(RyzenSmu.ReadPboOnce, Thread.Sleep);
    public static PboReading ReadLimits() => Read(RyzenSmu.ReadPboOnce, Thread.Sleep, r => r.Complete);

    public static PboReading ReadRequested(PboValues request)
    {
        var fields = request.Fields().Where(p => p.Value != null).ToArray();
        var live = Read(RyzenSmu.ReadPboOnce, Thread.Sleep, r => fields.All(p => r.Status[p.Key] is "ok" or "unsupported"));
        var missing = fields.Where(p => live.Status[p.Key] != "ok")
            .Select(p => $"{p.Key} {p.Value} → null ({live.Status[p.Key]})").ToArray();
        if (missing.Length > 0) Log.Write($"PBO  {string.Join(" / ", missing)}  {live.Detail}", "WARN");
        return live;
    }

    internal static PboReading Read(Func<PboReading> sample, Action<int> wait, Func<PboReading, bool>? ready = null)
    {
        bool Complete(PboReading r) => ready?.Invoke(r) ?? (r.Issues.Length == 0);
        var live = sample();
        if (Complete(live)) return live;
        string first = $"{live.Issues} {live.Detail}";
        int attempts = 1;
        while (attempts < 3 && !Complete(live))
        {
            wait(50 * attempts++);
            live = sample();
        }
        // get_tuning may poll continuously. Keep one diagnostic per burst.
        long now = Environment.TickCount64;
        if (now >= Interlocked.Read(ref _nextReadWarning))
        {
            Interlocked.Exchange(ref _nextReadWarning, now + 10000);
            bool ok = Complete(live);
            Log.Write($"PBO read ×{attempts}  {first} → " + (ok ? "OK" : $"{live.Issues} {live.Detail}"), ok ? "INFO" : "WARN");
        }
        return live;
    }

    // Only automatic restoration tolerates 1 W / 1 A rounding noise. A requested one-unit
    // edit must actually change the rounded reading to be verified.
    private static bool Near(int a, int b) => Math.Abs(a - b) <= 1;

    // Preserve each setting that survived sleep, even if a different setting was reset.
    public static PboSnapshot ResumeTarget(PboSnapshot saved, PboSnapshot? before, PboSnapshot now)
    {
        static int? Need(int? target, int? old, int? current) =>
            current is int n && (old is int o && Near(o, n) || target is int t && Near(t, n)) ? null : target;
        return new()
        {
            Fmax = now.Fmax != null && (now.Fmax == before?.Fmax || now.Fmax == saved.Fmax) ? null : saved.Fmax,
            Ppt = Need(saved.Ppt, before?.Ppt, now.Ppt),
            Edc = Need(saved.Edc, before?.Edc, now.Edc),
            Tdc = Need(saved.Tdc, before?.Tdc, now.Tdc),
        };
    }

    public static (PboValues Requested, PboValues Plan) RestorePlan(PboSnapshot saved, PboReading now, PboSnapshot? beforeSleep = null)
    {
        var v = now.Values;
        if (beforeSleep != null) saved = ResumeTarget(saved, beforeSleep, now.Snapshot);
        int? Need(string name, int? target, int? live)
        {
            if (target == null || now.Status[name] == "unsupported") return null;
            if (live == null) return target;
            return (name == "fmax" ? live == target : Near(live.Value, target.Value)) ? null : target;
        }
        var requested = new PboValues(Need("fmax", (int?)saved.Fmax, v.Fmax), Need("ppt", saved.Ppt, v.Ppt),
                                      Need("edc", saved.Edc, v.Edc), Need("tdc", saved.Tdc, v.Tdc), null);
        // Never write a setting blindly during recovery, even if another setting is readable.
        return (requested, new(v.Fmax.HasValue ? requested.Fmax : null, v.Ppt.HasValue ? requested.Ppt : null,
                               v.Edc.HasValue ? requested.Edc : null, v.Tdc.HasValue ? requested.Tdc : null, null));
    }

    // All callers run on a worker. No wait or retry is inside IoLock.
    public static PboResult Apply(PboValues requested, PboValues plan, PboReading before, string context,
                                  Dictionary<int, (int MaxPerf, int Highest)>? cppc = null)
    {
        if (plan.Fields().Values.Any(v => v != null)) cppc ??= CppcLimit.Snapshot();
        var result = Execute(requested, plan, before, RyzenSmu.WritePbo, RyzenSmu.ReadPboOnce, Thread.Sleep,
                             () => cppc == null || CppcLimit.RestoreSnapshot(cppc, context));
        if (!result.Verified || result.Polls > 1 || !result.Live.Complete)
        {
            var details = result.Verification.Select(p =>
                $"{p.Key} {p.Value.Requested} → {p.Value.Actual?.ToString() ?? "null"} SMU={p.Value.Command ?? "-"} {p.Value.Result}");
            string retry = result.FirstIssue == null || result.FirstIssue == $"{result.Live.Issues} {result.Live.Detail}"
                ? "" : $"{result.FirstIssue} → ";
            Log.Write($"{context} ×{result.Polls} {retry}{string.Join(" / ", details)}  {result.Live.Issues} {result.Live.Detail}",
                      result.Verified && result.Live.Complete ? "INFO" : "WARN");
        }
        return result;
    }

    internal static PboResult Execute(PboValues requested, PboValues plan, PboReading before,
        Func<string, int, string> send, Func<PboReading> sample, Action<int> wait, Func<bool> restoreCppc)
    {
        var commands = new Dictionary<string, string>();
        foreach (var (name, value) in plan.Fields())
            if (value is int target) commands[name] = send(name, target);

        bool cppc = restoreCppc();
        var checks = new Dictionary<string, PboCheck>();
        var live = before;
        int polls = 0;
        string? firstIssue = null;
        // Wait for the PM table to catch up. Recheck the whole request in one frame,
        // including fields already at target. Never repeat a write on a mismatch.
        int[] delays = [250, 100, 150, 200];
        do
        {
            if (commands.Count > 0)
            {
                wait(delays[polls++]);
                live = sample();
            }
            var actual = live.Values.Fields();
            foreach (var (name, value) in requested.Fields())
            {
                if (value is not int target) continue;
                string? command = commands.GetValueOrDefault(name);
                int? got = actual[name];
                string result = command is not (null or "OK") ? "command_failed"
                    : got == null ? "unavailable" : got == target ? "matched" : "mismatch";
                checks[name] = new(target, got, command, result);
            }
            if (commands.Count == 0 || checks.Values.All(c => c.Actual == c.Requested)) break;
            if (firstIssue == null && live.Issues.Length > 0) firstIssue = $"{live.Issues} {live.Detail}";
        } while (polls < delays.Length);
        return new(live, checks, cppc, polls, firstIssue);
    }
}
