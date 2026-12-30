using System.Text.Json;

namespace RyzenPboStudio;

internal static class PboTests
{
    public static void Run()
    {
        using var ppt = new PboLimitBox { Minimum = 30, Maximum = 1000, Increment = 5 };
        ppt.SetReading(null);
        Check.That(ppt.Text == "" && ppt.Target == null && ppt.Change == null, "missing reading has no implicit target");
        ppt.Text = "30";
        Check.That(ppt.Change == 30, "explicit input equal to the internal minimum counts");
        ppt.SetReading(null);
        Check.That(ppt.Target == null, "failed refresh does not retain a previous edit");
        ppt.Value = 150;
        Check.That(ppt.Change == 150, "explicit PPT accepted when unreadable");
        var request = new MainForm.PboWrite(null, ppt.Change, null, null, null);
        Check.That(request.Changes(new PboSnapshot()) == request, "PPT alone never submits EDC or TDC placeholders");
        ppt.SetReading(142);
        Check.That(ppt.Target == 142 && ppt.Change == null, "refresh is not a pending edit");
        ppt.Value = 160;
        ppt.Value = 142;
        Check.That(ppt.Change == null, "reverting an edit clears the request");
        ppt.Confirm(160, 160);
        Check.That(ppt.Change == 142, "second edit back to original value survives an in-flight write");
        ppt.Confirm(142, 160);
        Check.That(ppt.Change == 142, "failed changes stay pending");
        ppt.Confirm(142, 142);
        Check.That(ppt.Change == null, "confirmed changes clear the edit");
        ppt.Value = 160;
        ppt.Confirm(160, 140);
        ppt.Value = 142;
        Check.That(ppt.Change == 142, "old reading is no longer current after a mismatch");
        ppt.Confirm(142, null);
        ppt.Value = 140;
        Check.That(ppt.Change == 140, "failed verification drops the previous reading");
        ppt.SetReading(1001);
        Check.That(ppt.Target == null, "an out-of-range reading never becomes a clamped write");
        ppt.SetTarget(1000);
        Check.That(ppt.Change == 1000, "profile explicitly sets an unlocked limit");
        ppt.SetReading(999);
        Check.That(ppt.Target == 999 && ppt.Change == null, "unlocked reading remains valid");
        ppt.SetReading(null);
        ppt.Text = "30";
        Check.That(ppt.Change == 30, "typed minimum replaces the previous reading");
        using var fmax = new PboLimitBox { Minimum = 0, Maximum = 7000, Increment = 25 };
        fmax.SetReading(0);
        Check.That(fmax.Target == null && fmax.Change == null, "failed frequency read yields no BIOS or CPU target");
        fmax.SetReading(5700);
        fmax.SetTarget(5700);
        Check.That(fmax.Change == 5700, "profile load remains explicit even with the same displayed value");
        Check.That(new MainForm.PboWrite(fmax.Change, null, null, null, null).Changes(new PboSnapshot { Fmax = 5700 }).Empty,
                   "no writes at all for matching loaded Fmax");

        var live = new PboSnapshot { Fmax = 5700, Ppt = 150, Tdc = 125 };
        var plan = new MainForm.PboWrite(5700, 150, 180, 125, 2);
        Check.That(plan.Changes(live) == new MainForm.PboWrite(null, null, 180, null, 2),
                   "skip equal Fmax and limits, preserve explicit EDC and Scalar");
        Check.That((plan with { Fmax = 5725 }).Changes(live).Fmax == 5725, "changed Fmax can be written");
        Check.That((plan with { Fmax = 0 }).Changes(live).Fmax == null, "zero is never a valid Fmax");
        Check.That(plan.Changes(new PboSnapshot()).Fmax == null, "unavailable Fmax is never written blindly");
        Check.That((plan with { Fmax = null }).Changes(live).Fmax == null, "unsupported Fmax stays disabled");
        var old = JsonSerializer.Deserialize<PboSnapshot>("""{"fmax":5650}""")!;
        Check.That(old.Fmax == 5650 && JsonSerializer.Serialize(old).Contains("\"fmax\":5650"), "existing PBO history stays compatible");
    }
}
