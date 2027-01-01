using System.Text.Json;
using ZenStates.Core.SMUSettings;

namespace RyzenPboStudio;

internal static class PboControlTests
{
    private static PboReading Frame(PboValues values, string missing = "unsupported") =>
        new(values, values.Fields().ToDictionary(p => p.Key, p => p.Value != null ? "ok" : missing));

    private static string? SaveError(PboReading r)
    {
        try { r.RequireProfile(); return null; }
        catch (AiException e) { return e.Code; }
    }

    public static void Run()
    {
        // Command maps only. Never create Cpu or send a mailbox command.
        var zen3 = new Zen3Settings();
        var zen4 = new Zen4Settings();
        var zen5 = new Zen5Settings();
        var rembrandt = new APUSettings1_Rembrandt();
        var mobile = new APUSettings1_Phoenix();
        var halo = ZenStates.Core.GetMaintainedSettings.GetByType(ZenStates.Core.Cpu.CodeName.StrixHalo);
        var point = ZenStates.Core.GetMaintainedSettings.GetByType(ZenStates.Core.Cpu.CodeName.StrixPoint);
        Check.That(halo.Rsmu.SMU_MSG_GetDldoPsmMargin == 0x60 && point.Rsmu.SMU_MSG_GetDldoPsmMargin == 0xAF,
                   "Strix Halo has its own CO getter; the Strix Point one reports +525 on every core");
        Check.That(halo.Mp1Smu.SMU_MSG_SetDldoPsmMargin == 0x4B &&
                   new[] { "ppt", "tdc", "edc", "fmax", "scalar" }.All(key => RyzenSmu.SupportsPbo(halo, key)),
                   "Strix Halo retains its separate CO setter and PBO commands");
        Check.That(halo.Rsmu.SMU_MSG_GetCurveShaperMargin == 0 && halo.Rsmu.SMU_MSG_SetCurveShaperMargin == 0
                   && zen5.Rsmu.SMU_MSG_GetCurveShaperMargin != 0 && zen5.Rsmu.SMU_MSG_SetCurveShaperMargin != 0,
                   "Strix Halo does not inherit desktop Curve Shaper commands");
        Check.That(!RyzenSmu.SupportsPbo(zen3, "fmax") && RyzenSmu.SupportsPbo(zen3, "tdc")
            && RyzenSmu.SupportsPbo(zen4, "fmax") && RyzenSmu.SupportsPbo(zen5, "scalar"), "desktop message capabilities");
        Check.That(!RyzenSmu.SupportsPbo(rembrandt, "fmax") && rembrandt.Rsmu.SMU_MSG_GetBoostLimitFrequency == 0x42
                   && new[] { "ppt", "tdc", "edc" }.All(key => RyzenSmu.SupportsPbo(rembrandt, key)),
                   "Rembrandt keeps Fmax readback and power limits without Fmax writes");
        Check.That(RyzenSmu.SupportsPbo(mobile, "fmax") && mobile.Rsmu.SMU_MSG_SetBoostLimitFrequencyAllCores == 0x47
                   && !RyzenSmu.SupportsPbo(new APUSettings1_Cezanne(), "fmax"), "Phoenix retains Fmax writes and Cezanne has none");
        mobile.Rsmu.SMU_MSG_SetEDCVDDLimit = 0;
        Check.That(RyzenSmu.SupportsPbo(mobile, "edc"), "MP1-only EDC");
        mobile.Mp1Smu.SMU_MSG_SetEDCVDDLimit = 0;
        Check.That(!RyzenSmu.SupportsPbo(mobile, "edc") && RyzenSmu.SupportsPbo(mobile, "ppt"), "independent mobile limits");
        Check.That(RyzenSmu.ScalarReading(1.00001f) == 1 && RyzenSmu.ScalarReading(10) == 10 &&
                   new[] { 0, 1.4f, 11, float.PositiveInfinity, float.NaN }.All(x => RyzenSmu.ScalarReading(x) == null),
                   "bad or fractional scalar cannot verify Auto");

        var old = Frame(new(null, 395, 190, 160, 1));
        var actual = Frame(new(null, 270, 190, 160, 1));
        var full = Frame(new(5500, 162, 180, 120, 1));
        var unavailable = PboReading.Failed("busy");
        Check.That(SaveError(old) == null && SaveError(Frame(new(null, 45, null, 30, null))) == null,
                   "save only supported values, without requiring Fmax, Scalar or an absent current limit");
        Check.That(SaveError(Frame(new(null, null, null, null, 2))) == "unsupported", "Scalar alone is not a profile");
        foreach (var code in new[] { "read_failed", "layout_unknown", "invalid_data" })
            Check.That(SaveError(Frame(full.Values with { Tdc = null }, code)) == "read_failed", $"missing supported TDC: {code}");
        Check.That(SaveError(Frame(full.Values with { Scalar = null }, "invalid_data")) == null, "Scalar is excluded from saves");

        int attempts = 0;
        var waits = new List<int>();
        var read = PboControl.Read(() => ++attempts < 3 ? unavailable : actual, waits.Add);
        Check.That(read == actual && attempts == 3 && waits is [50, 100], "transient failures retry fresh reads");
        attempts = 0;
        read = PboControl.Read(() => { attempts++; return unavailable; }, _ => { });
        Check.That(!read.Snapshot.HasValues && attempts == 3, "bounded failure never reuses a prior frame");

        var request = new PboValues(null, 270, 255, 210, 1);
        var plan = AiGuard.PlanPbo(request, old.Values, AiGuard.PboCeiling(old.Values, false, 2), 3700);
        var sent = new List<string>();
        PboResult Apply(PboValues wanted, PboValues changes, Func<PboReading> next, string? rejected = null, bool cppc = true)
        {
            sent.Clear();
            waits.Clear();
            return PboControl.Execute(wanted, changes, old,
                (name, value) => { sent.Add(name); return name == rejected ? "CMD_REJECTED_BUSY" : "OK"; },
                next, waits.Add, () => cppc);
        }
        var r = Apply(request, plan, () => Frame(new(null, null, null, null, 1), "layout_unknown"));
        Check.That(!r.Verified && r.Written && !r.CanSave && r.Verification["ppt"].Result == "unavailable"
            && !r.Live.Snapshot.HasValues, "log 128: all commands OK and no PM readback cannot verify or seed recovery");
        Check.That(sent is ["ppt", "edc", "tdc"] && waits.Count == 4 && waits.Sum() <= 750, "bounded polling without rewrites");
        r = Apply(request, plan, () => actual);
        Check.That(!r.Verified && !r.CanSave && r.Verification["ppt"].Result == "matched" &&
            r.Verification["tdc"] is { Command: "OK", Actual: 160, Result: "mismatch" } &&
            r.Live.Snapshot is { Ppt: 270, Edc: 190, Tdc: 160 }, "partial effect journals only measured limits");
        var response = JsonSerializer.SerializeToElement(r.Response(), AiProtocol.Json);
        Check.That(!response.GetProperty("verified").GetBoolean() && response.GetProperty("failed").GetArrayLength() == 2 &&
            response.GetProperty("verification").GetProperty("scalar").GetProperty("command").ValueKind == JsonValueKind.Null &&
            response.GetProperty("pbo_status").GetProperty("fmax").GetString() == "unsupported", "protocol 1 response");

        int poll = 0;
        r = Apply(request, plan, () => ++poll switch { 1 => unavailable, 2 => actual, _ => Frame(request) });
        Check.That(r.Verified && r.CanSave && r.Polls == 3 && sent.Count == 3, "delayed complete readback");
        Check.That(r.FirstIssue?.Contains("busy") == true, "transient read failure retained for retry diagnostics");
        poll = 0;
        r = Apply(request, plan, () => ++poll % 2 == 1 ? Frame(request with { Edc = null }, "invalid_data")
                                                      : Frame(request with { Tdc = null }, "read_failed"));
        Check.That(!r.Verified && r.Live.Snapshot is { Tdc: null, Edc: 255 },
                   "different incomplete frames must never be combined into a successful reading");
        r = Apply(request, plan, () => Frame(request with { Scalar = 2 }));
        Check.That(!r.Verified && r.Verification["scalar"] is { Result: "mismatch", Command: null },
                   "an already-matching requested value must still match after other changes");
        r = Apply(request, plan, () => Frame(request), "tdc");
        Check.That(!r.Verified && r.Verification["tdc"].Result == "command_failed" && r.Verification["edc"].Result == "matched",
                   "rejected command remains explicit even when the reading matches");
        r = Apply(request, plan, () => Frame(request), cppc: false);
        Check.That(!r.Verified && !r.CanSave, "CPPC restore failure is not success");
        var pptOnly = new PboValues(null, 270, null, null, null);
        poll = 0;
        r = Apply(pptOnly, pptOnly, () => ++poll == 1 ? Frame(pptOnly, "read_failed") : unavailable);
        Check.That(r.Verified && !r.CanSave && r.Polls == 1 && r.Verification.Count == 1, "unrequested missing fields only block persistence");
        r = Apply(pptOnly, pptOnly, () => Frame(pptOnly with { Ppt = 269 }));
        Check.That(!r.Verified, "one-watt edit must actually take effect");
        r = Apply(new(null, 395, null, null, null), new(null, null, null, null, null), () => throw new Exception());
        Check.That(r.Verified && !r.Written && !r.CanSave && waits.Count == 0, "no-op must not seed a startup profile");
        var scalarOnly = new PboValues(null, null, null, null, 2);
        r = Apply(scalarOnly, scalarOnly, () => Frame(old.Values with { Scalar = 2 }));
        Check.That(r.Verified && !r.CanSave && r.ChangedFrom(old), "Scalar changes the test but is not a restorable limit");
        r = Apply(pptOnly, pptOnly, () => old, "ppt");
        Check.That(!r.Verified && !r.ChangedFrom(old), "rejected command with unchanged readback preserves progress");
        var clocks = new PboValues(5500, null, null, null, 2);
        r = Apply(clocks, clocks, () => full with { Values = full.Values with { Fmax = 5525 } });
        Check.That(!r.Verified && r.Verification.Values.All(c => c.Result == "mismatch"), "exact MHz and Scalar comparisons");
        r = Apply(clocks, clocks, () => Frame(full.Values with { Scalar = 2 }));
        Check.That(r.Verified && r.Live.Snapshot.Fmax == 5500 && !JsonSerializer.Serialize(r.Live.Snapshot).Contains("scalar"),
                   "verified Scalar does not enter a recovery record");

        var saved = new PboSnapshot { Fmax = 5500, Ppt = 269, Edc = 255, Tdc = 210 };
        var partial = Frame(actual.Values with { Tdc = null });
        partial.Status["tdc"] = "read_failed";
        var (needed, changes) = PboControl.RestorePlan(saved, partial);
        Check.That(needed is { Fmax: null, Ppt: null, Edc: 255, Tdc: 210 } && changes == needed with { Tdc = null },
                   "restore skips unsupported, near and unreadable values without hiding missing TDC");
        var pending = PboControl.ResumeTarget(saved, old.Snapshot, unavailable.Snapshot);
        var again = PboControl.RestorePlan(pending, old, old.Snapshot);
        Check.That(again.Plan.Fields().Values.All(v => v == null), "recovered sleep read keeps surviving settings");
        var wake = PboControl.ResumeTarget(saved, old.Snapshot, actual.Snapshot);
        Check.That(wake is { Edc: null, Tdc: null, Ppt: null, Fmax: 5500 }, "sleep preserves unchanged manual limits and flags missing readings");
    }
}
