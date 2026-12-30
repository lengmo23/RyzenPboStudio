namespace RyzenPboStudio;

/// <summary>A checked start_test request in the program's own terms.</summary>
internal sealed record AiTestPlan(string Mode, int Seconds, int Rounds, string Scope, int Ccd, List<int> Cores, bool AutoAdjust,
                                  List<(string Test, int Rounds, int Seconds)>? Steps, List<string>? ComboTests, int? ComboRounds, int? ComboSeconds);

/// <summary>Limits on what an AI client may write or run. The SMU layer does not check ranges, so every AI value passes here.</summary>
internal static class AiGuard
{
    /// <summary>Largest CO or CS decrease per value in one write.</summary>
    public const int MaxDecrease = 5;
    public const int CsMin = -50, CsMax = 30;
    public const int PptMin = 30, CurrentMin = 10, ScalarMax = 10, FmaxStep = 25;
    /// <summary>Lowest start CO of a voltage alignment, which then lowers CO on its own down to the CPU's minimum.</summary>
    public const int AlignStartMin = -30;
    public const int CcdLimitMin = 3000, CcdLimitMax = 7000;
    /// <summary>PPT / TDC / EDC AI may raise a desktop CPU to, even when it runs at lower stock limits such as 88 W.</summary>
    private static readonly (int Ppt, int Tdc, int Edc) OneCcdPbo = (162, 120, 180), TwoCcdPbo = (270, 210, 255);
    /// <summary>Highest DRAM VDD / VDDQ every DDR5 PMIC applies. Above it the board and PMIC decide, and AI may not choose values of its own.</summary>
    public const int StandardDramMv = 1430;
    /// <summary>Highest CPU VDDIO AI may fill in: on a laptop 0.1 V above the AM5 default, on a desktop above the 1.40 V the presets use.</summary>
    public const int LaptopCpuVddioMv = 1200, DesktopCpuVddioMv = 1500;
    public const int MaxSeconds = 3600, MaxRounds = 1000;

    public static readonly string[] Bands = { "min", "low", "med", "high", "max" };
    public static readonly string[] Temps = { "low", "med", "high" };

    private static AiException Bad(string message) => new("invalid_params", message);
    private static AiException OutOfRange(string message) => new("out_of_range", message);

    /// <summary>Full CO list to write: the requested cores changed, all others kept. Fused-off cores stay 0.</summary>
    public static List<int> PlanCo(CoParams p, IReadOnlyList<int?> current, IReadOnlyList<bool> disabled, int coMin, int coMax)
    {
        if (p.Cores is not { Count: > 0 } cores) throw Bad("cores must list at least one {core, co}.");
        // Every core is written, so an unreadable one cannot be kept.
        var unread = Enumerable.Range(0, current.Count).Where(i => !disabled[i] && current[i] == null).ToList();
        if (unread.Count > 0)
            throw new AiException("read_failed", $"Current CO of core {string.Join(", ", unread)} cannot be read; nothing was written.");

        var target = current.Select(v => v ?? 0).ToList();
        var seen = new HashSet<int>();
        foreach (var c in cores)
        {
            if (c is not { Core: { } core, Co: { } co }) throw Bad("Each entry needs core and co.");
            if (core < 0 || core >= current.Count) throw Bad($"Core {core} does not exist; cores are 0 to {current.Count - 1}.");
            if (disabled[core]) throw Bad($"Core {core} is disabled on this CPU.");
            if (!seen.Add(core)) throw Bad($"Core {core} is listed twice.");
            if (co < coMin || co > coMax) throw OutOfRange($"Core {core}: CO {co} is outside {coMin} to {coMax}.");
            int now = target[core];
            if (co < now - MaxDecrease)
                throw new AiException("step_too_large", $"Core {core}: CO {now} -> {co} lowers it by more than {MaxDecrease} in one write.");
            target[core] = co;
        }
        return target;
    }

    /// <summary>The values that differ from the CPU's; null marks one that is not written.</summary>
    public static PboValues PlanPbo(PboValues p, PboValues current, PboValues ceiling, int fmaxMin,
                                    IReadOnlyDictionary<string, string>? status = null)
    {
        if (p is { Fmax: null, Ppt: null, Edc: null, Tdc: null, Scalar: null }) throw Bad("Give at least one of fmax, ppt, edc, tdc, scalar.");
        if (p.Fmax is { } f && f % FmaxStep != 0) throw OutOfRange($"fmax must be a multiple of {FmaxStep} MHz.");

        int? Check(string name, int? want, int? now, int? max, int min)
        {
            if (want is not { } w) return null;
            if (now is not { } n)
            {
                if (status != null && status[name] != "unsupported")
                    throw new AiException("read_failed", $"{name} could not be read ({status[name]}). Nothing was written.");
                throw new AiException("unsupported", $"{name} cannot be read or written on this CPU.");
            }
            if (max is not { } m) throw new AiException("above_ceiling", $"{name} had no readable value when writes were allowed, so it has no ceiling.");
            if (w < min) throw OutOfRange($"{name} {w} is below the minimum {min}.");
            if (w > m) throw new AiException("above_ceiling", $"{name} {w} is above {m}, the highest value AI may write. Only the user can set more.");
            return w == n ? null : w;
        }
        return new PboValues(
            Check("fmax", p.Fmax, current.Fmax, ceiling.Fmax, fmaxMin),
            Check("ppt", p.Ppt, current.Ppt, ceiling.Ppt, PptMin),
            Check("edc", p.Edc, current.Edc, ceiling.Edc, CurrentMin),
            Check("tdc", p.Tdc, current.Tdc, ceiling.Tdc, CurrentMin),
            Check("scalar", p.Scalar, current.Scalar, ceiling.Scalar is { } s ? Math.Min(s, ScalarMax) : null, 1));
    }

    /// <summary>Highest PBO values AI may write: the ones in effect at the grant, on desktops at least the recommended power and
    /// current limits. Fmax and Scalar never go above the grant; a value the CPU does not offer stays null.</summary>
    public static PboValues PboCeiling(PboValues granted, bool laptop, int ccds)
    {
        if (laptop) return granted;
        var rec = ccds > 1 ? TwoCcdPbo : OneCcdPbo;
        return granted with
        {
            Ppt = granted.Ppt is { } ppt ? Math.Max(ppt, rec.Ppt) : null,
            Tdc = granted.Tdc is { } tdc ? Math.Max(tdc, rec.Tdc) : null,
            Edc = granted.Edc is { } edc ? Math.Max(edc, rec.Edc) : null,
        };
    }

    /// <summary>Full Curve Shaper grid to write: the requested cells changed, all others kept.</summary>
    public static int[,] PlanCs(CsParams p, int[,] current)
    {
        if (p.Cells is not { Count: > 0 } cells) throw Bad("cells must list at least one {band, temp, value}.");
        var target = (int[,])current.Clone();
        var seen = new HashSet<(int, int)>();
        foreach (var c in cells)
        {
            int band = Array.IndexOf(Bands, c?.Band), temp = Array.IndexOf(Temps, c?.Temp);
            if (band < 0) throw Bad($"band must be one of {string.Join(", ", Bands)}.");
            if (temp < 0) throw Bad($"temp must be one of {string.Join(", ", Temps)}.");
            if (c!.Value is not { } value) throw Bad("Each cell needs a value.");
            string name = $"{c.Band}/{c.Temp}";
            if (!seen.Add((band, temp))) throw Bad($"{name} is listed twice.");
            if (value is < CsMin or > CsMax) throw OutOfRange($"{name}: {value} is outside {CsMin} to {CsMax}.");
            int now = target[band, temp];
            if (value < now - MaxDecrease)
                throw new AiException("step_too_large", $"{name}: {now} -> {value} lowers it by more than {MaxDecrease} in one write.");
            target[band, temp] = value;
        }
        return target;
    }

    public static int PlanAlign(AlignParams p, int coMin, int coMax)
    {
        int min = Math.Max(AlignStartMin, coMin);
        if (p.StartCo is not { } start) throw Bad("start_co is required.");
        return start >= min && start <= coMax ? start : throw OutOfRange($"start_co {start} is outside {min} to {coMax}.");
    }

    /// <summary>The CCD and its limit in MHz, 0 to undo the limit AI set.</summary>
    public static (int Ccd, int Mhz) PlanLimit(LimitParams p, int ccdCount)
    {
        if (p is not { Ccd: { } ccd, Mhz: { } mhz }) throw Bad("ccd and mhz are required.");
        if (ccd < 0 || ccd >= ccdCount) throw Bad($"ccd must be 0 to {ccdCount - 1}.");
        return mhz == 0 || mhz is >= CcdLimitMin and <= CcdLimitMax ? (ccd, mhz)
            : throw OutOfRange($"mhz must be {CcdLimitMin} to {CcdLimitMax}, or 0 to undo the limit.");
    }

    /// <summary>The cores of the CCD to limit, or null for the whole CCD.</summary>
    public static HashSet<int>? PlanLimitCores(LimitParams p, int coresPerCcd, IReadOnlyList<bool> disabled)
    {
        if (p.Cores is not { } cores) return null;
        if (p.Mhz == 0) throw Bad("mhz 0 undoes the limit of the whole CCD; omit cores.");
        if (cores.Count == 0) throw Bad("cores must not be empty; omit it for the whole CCD.");
        if (cores.Distinct().Count() != cores.Count) throw Bad("cores must not repeat a core.");
        foreach (int c in cores)
        {
            if (c < 0 || c >= disabled.Count || disabled[c]) throw Bad($"Core {c} does not exist or is disabled.");
            if (c / coresPerCcd != p.Ccd) throw Bad($"Core {c} is not on CCD{p.Ccd}.");
        }
        int enabled = Enumerable.Range(0, disabled.Count).Count(c => c / coresPerCcd == p.Ccd && !disabled[c]);
        return cores.Count == enabled ? null : cores.ToHashSet();
    }

    /// <summary>Checks a change of program options; at least one must be given.</summary>
    public static void CheckOptions(OptionParams p, int maxStep)
    {
        if (p is { CoBackoffStep: null, ConfirmExit: null, CloseToTray: null, HideAtStartup: null, CheckUpdates: null }) throw Bad("Give at least one option.");
        if (p.CoBackoffStep is { } step && (step < 1 || step > maxStep)) throw OutOfRange($"co_backoff_step must be 1 to {maxStep}.");
    }

    /// <summary>Checks a memory fill: a profile, a preset or a config file, values of its own, or values on top of one of them.</summary>
    public static void CheckMemory(MemFillParams p)
    {
        int sources = (p.Profile != null ? 1 : 0) + (p.Preset != null ? 1 : 0) + (p.Config != null ? 1 : 0);
        if (sources > 1) throw Bad("Give only one of profile, preset and config.");
        if (sources == 0 && p.Values is not { Count: > 0 }) throw Bad("Give profile, preset, config or values.");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in p.Values ?? new())
        {
            if (v is not { Function: { Length: > 0 } function, Value: { Length: > 0 } value }) throw Bad("Each value needs function and value.");
            if (!seen.Add(function)) throw Bad($"{function} is listed twice.");
            if (IsDramVoltage(function) && (MemConfigReader.Millivolts(value) is not { } mv || mv > StandardDramMv))
                throw OutOfRange($"{function} {value}: AI may set at most {StandardDramMv / 1000.0:F2} V itself. Higher voltages need a preset or the user.");
        }
    }

    public static bool IsDramVoltage(string function) =>
        function.Equals("Set VDDIO", StringComparison.OrdinalIgnoreCase) || function.Equals("Set DIMM VDDQ", StringComparison.OrdinalIgnoreCase);

    /// <summary>Refuses a DRAM voltage the memory may not get, or a high one from a config file, unless the user accepted it.</summary>
    public static void CheckDramVoltage(int targetMv, bool unlocked, bool fromFile, bool confirmed)
    {
        if (targetMv > StandardDramMv && fromFile && !confirmed)
            throw new AiException("voltage_unconfirmed", $"DRAM voltage {targetMv / 1000.0:F3} V in the config file is above {StandardDramMv / 1000.0:F2} V. " +
                                  "Ask the user, then repeat with confirm_high_voltage.");
        if (targetMv > StandardDramMv && !unlocked && !confirmed)
            throw new AiException("voltage_unconfirmed", $"DRAM voltage {targetMv / 1000.0:F3} V is above {StandardDramMv / 1000.0:F2} V and the BIOS reports high voltage as limited, " +
                                  "so the memory may get less than the timings need and fail to boot. Ask the user, then repeat with confirm_high_voltage.");
    }

    public static void CheckCpuVddio(int targetMv, bool laptop)
    {
        int max = laptop ? LaptopCpuVddioMv : DesktopCpuVddioMv;
        if (targetMv > max)
            throw OutOfRange($"Nothing was filled in. CPU VDDIO {targetMv / 1000.0:F3} V is above {max / 1000.0:F2} V, the most AI may fill in on a {(laptop ? "laptop. Do not use desktop presets here." : "desktop.")}");
    }

    /// <summary>Which parts of a profile request apply.</summary>
    public static (bool Co, bool Pbo, bool Cs) PlanProfile(ProfileParams p) =>
        p.Co == true || p.Pbo == true || p.Cs == true ? (p.Co == true, p.Pbo == true, p.Cs == true)
            : throw Bad("Set at least one of co, pbo and cs to true.");

    /// <summary>Checks a test request. SEQ without steps and COMBO without tests use the plan saved in the program.</summary>
    public static AiTestPlan PlanTest(TestParams p, IReadOnlyList<string> tests, string benchMode, IReadOnlyList<bool> disabled, int ccdCount,
                                      int defaultSeconds, int defaultRounds)
    {
        string Known(string? name) => tests.FirstOrDefault(t => string.Equals(t, name, StringComparison.OrdinalIgnoreCase))
                                      ?? throw Bad($"Unknown test \"{name}\"; use one of {string.Join(", ", tests)}.");
        static int Count(string name, int? value, int fallback, int max)
        {
            int v = value ?? fallback;
            return v >= 1 && v <= max ? v : throw OutOfRange($"{name} must be 1 to {max}.");
        }
        int Seconds(int? v) => Count("seconds", v, defaultSeconds, MaxSeconds);
        int Rounds(int? v) => Count("rounds", v, defaultRounds, MaxRounds);

        if (string.IsNullOrWhiteSpace(p.Mode)) throw Bad($"mode is required: one of {string.Join(", ", tests)}, {benchMode}, SEQ, COMBO.");
        bool Is(string mode) => string.Equals(p.Mode, mode, StringComparison.OrdinalIgnoreCase);
        string test = Is("SEQ") ? "SEQ" : Is("COMBO") ? "COMBO" : Is(benchMode) ? benchMode : Known(p.Mode);
        if (test != "SEQ" && p.Steps != null) throw Bad("steps only applies to mode SEQ.");
        if (test != "COMBO" && p.Tests != null) throw Bad("tests only applies to mode COMBO.");

        List<(string, int, int)>? steps = null;
        if (test == "SEQ")
        {
            if (p.Seconds != null || p.Rounds != null) throw Bad("Mode SEQ takes seconds and rounds per step.");
            steps = p.Steps?.Select(s => (Known(s?.Test), Rounds(s!.Rounds), Seconds(s.Seconds))).ToList();
            if (steps is { Count: < 2 or > 6 }) throw Bad("steps must have 2 to 6 entries.");
            if (steps != null && steps.Select(s => s.Item1).Distinct().Count() != steps.Count) throw Bad("steps must not repeat a test.");
        }
        List<string>? combo = null;
        if (test == "COMBO")
        {
            combo = p.Tests?.Select(Known).ToList();
            if (combo is { Count: < 2 }) throw Bad("tests must have at least 2 entries.");
            if (combo != null && combo.Distinct().Count() != combo.Count) throw Bad("tests must not repeat a test.");
        }

        string scope = p.Scope?.ToLowerInvariant() ?? "all";
        if (scope != "ccd" && p.Ccd != null) throw Bad("ccd only applies to scope ccd.");
        if (scope != "custom" && p.Cores != null) throw Bad("cores only applies to scope custom.");
        if (test == benchMode && scope != "all") throw Bad($"{benchMode} always runs on all cores.");
        switch (scope)
        {
            case "all":
                break;
            case "ccd" or "each_ccd" when ccdCount < 2:
                throw Bad("This CPU has one CCD; use scope all.");
            case "ccd":
                if (p.Ccd is not { } ccd || ccd < 0 || ccd >= ccdCount) throw Bad($"ccd must be 0 to {ccdCount - 1}.");
                break;
            case "each_ccd":
                break;
            case "custom":
                if (p.Cores is not { Count: > 0 } cores) throw Bad("scope custom needs cores.");
                if (cores.Distinct().Count() != cores.Count) throw Bad("cores must not repeat a core.");
                foreach (int c in cores)
                    if (c < 0 || c >= disabled.Count || disabled[c]) throw Bad($"Core {c} does not exist or is disabled.");
                break;
            default:
                throw Bad("scope must be all, ccd, each_ccd or custom.");
        }

        // COMBO keeps the saved counts unless given; a new test list starts from the defaults.
        int? comboRounds = test != "COMBO" || combo == null && p.Rounds == null ? null : Rounds(p.Rounds);
        int? comboSeconds = test != "COMBO" || combo == null && p.Seconds == null ? null : Seconds(p.Seconds);
        return new AiTestPlan(test, Seconds(p.Seconds), Rounds(p.Rounds),
                              scope switch { "ccd" => "CCD", "each_ccd" => "EACH", "custom" => "CUSTOM", _ => "ALL" },
                              p.Ccd ?? 0, p.Cores?.Order().ToList() ?? new(), p.AutoAdjust ?? true, steps, combo, comboRounds, comboSeconds);
    }
}
