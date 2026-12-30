using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RyzenPboStudio;

/// <summary>Disables processor idle (power plan IDLEDISABLE) so every core stays in C0 and runs at its allowed clock.
/// The original AC/DC values are saved to profiles\ before the change, so a crash is undone at the next start.
/// Disable / Release nest: idle comes back only when the last holder releases it.</summary>
internal static class ProcessorIdle
{
    private static readonly Guid SubProcessor = new("54533251-82be-4824-96c1-47b60b740d00");
    private static readonly Guid IdleDisable = new("5d76a2ca-e8c0-402f-a133-2158492d58ad");

    private sealed class Saved
    {
        [JsonPropertyName("scheme")] public Guid Scheme { get; set; }
        [JsonPropertyName("ac")] public uint Ac { get; set; }
        [JsonPropertyName("dc")] public uint Dc { get; set; }
    }

    private static string FlagPath => Path.Combine(Workspace.ProfilesDir, "idle_restore.json");

    private static readonly object Gate = new();
    private static int _holds;

    /// <summary>Disables idle on the active power plan, or adds a holder when it is already disabled by this program.
    /// False (nothing left changed) on failure.</summary>
    public static bool Disable()
    {
        lock (Gate)
        {
            if (_holds > 0) { _holds++; return true; }
            if (!DisableNow()) return false;
            _holds = 1;
            return true;
        }
    }

    /// <summary>Drops one holder; the last one restores the saved idle values. True when nothing is left pending.</summary>
    public static bool Release()
    {
        lock (Gate)
        {
            if (_holds > 1) { _holds--; return true; }
            _holds = 0;
            return Restore();
        }
    }

    private static bool DisableNow()
    {
        try
        {
            if (!Restore()) return false;   // never overwrite values still waiting to be restored
            if (ActiveScheme() is not { } scheme) return false;
            if (!Read(scheme, out uint ac, out uint dc)) return false;
            Directory.CreateDirectory(Workspace.ProfilesDir);
            DurableIO.WriteAllText(FlagPath, JsonSerializer.Serialize(new Saved { Scheme = scheme, Ac = ac, Dc = dc }));
            if (Write(scheme, 1, 1) && Read(scheme, out uint ac1, out _) && ac1 == 1) return true;
            Restore();
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to disable processor idle: {0}", e.Message), "ERROR");
            Restore();
        }
        return false;
    }

    /// <summary>Writes back the saved idle values; true when nothing is pending.</summary>
    private static bool Restore()
    {
        try
        {
            if (!File.Exists(FlagPath)) return true;
            var s = JsonSerializer.Deserialize<Saved>(File.ReadAllText(FlagPath));
            if (s == null || !Write(s.Scheme, s.Ac, s.Dc)) throw new IOException("PowerWriteValueIndex");
            File.Delete(FlagPath);
            return true;
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to restore processor idle: {0}", e.Message), "ERROR");
            return false;
        }
    }

    /// <summary>Startup: undoes an idle change left by a crash while measuring.</summary>
    public static void RecoverIfPending()
    {
        if (File.Exists(FlagPath) && Restore())
            Log.Write(L.T("Restored the processor idle setting left by an interrupted calibration"), "WARN");
    }

    private static Guid? ActiveScheme()
    {
        if (PowerGetActiveScheme(IntPtr.Zero, out IntPtr p) != 0 || p == IntPtr.Zero) return null;
        try { return Marshal.PtrToStructure<Guid>(p); }
        finally { LocalFree(p); }
    }

    // PROCFREQMAX is in MHz. PROCTHROTTLEMAX is a percentage, never a clock conversion.
    internal static (int MHz, int Percent) ReadLimits()
    {
        var line = SystemInformation.PowerStatus.PowerLineStatus;
        if (line == PowerLineStatus.Unknown || ActiveScheme() is not { } scheme) return default;
        int ReadValue(Guid key)
        {
            Guid sub = SubProcessor;
            uint value;
            uint result = line == PowerLineStatus.Online
                ? PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref key, out value)
                : PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref key, out value);
            return result == 0 ? (int)value : 0;
        }
        int mhz = ReadValue(new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e100"));
        int percent = ReadValue(new Guid("bc5038f7-23e0-4960-96da-33abaf5935ec"));
        return (mhz is > 0 and <= 10000 ? mhz : 0, percent is > 0 and < 100 ? percent : 0);
    }

    private static bool Read(Guid scheme, out uint ac, out uint dc)
    {
        Guid sub = SubProcessor, set = IdleDisable;
        dc = 0;
        return PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref set, out ac) == 0
            && PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref set, out dc) == 0;
    }

    /// <summary>Writes both values and re-applies the plan when it is the active one.</summary>
    private static bool Write(Guid scheme, uint ac, uint dc)
    {
        Guid sub = SubProcessor, set = IdleDisable;
        if (PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref set, ac) != 0) return false;
        if (PowerWriteDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref set, dc) != 0) return false;
        return ActiveScheme() != scheme || PowerSetActiveScheme(IntPtr.Zero, ref scheme) == 0;
    }

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(IntPtr userRootPowerKey, out IntPtr activePolicyGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveScheme(IntPtr userRootPowerKey, ref Guid schemeGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadACValueIndex(IntPtr rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid,
                                                     ref Guid settingGuid, out uint value);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadDCValueIndex(IntPtr rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid,
                                                     ref Guid settingGuid, out uint value);

    [DllImport("powrprof.dll")]
    private static extern uint PowerWriteACValueIndex(IntPtr rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid,
                                                      ref Guid settingGuid, uint value);

    [DllImport("powrprof.dll")]
    private static extern uint PowerWriteDCValueIndex(IntPtr rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid,
                                                      ref Guid settingGuid, uint value);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);
}
