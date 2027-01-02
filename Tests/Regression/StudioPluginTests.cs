using System.Drawing.Imaging;
using RyzenPboStudio.CurveShaper;

namespace RyzenPboStudio;

// Exercise the actual sidebar, window management and form classes without starting
// the hardware host or touching the user's settings, monitor or coverage history.
internal static class StudioPluginTests
{
    private sealed class OfflineSource : ICurveSource
    {
        public bool Closed;
        public string Hint => "test";
        public void Dispose() => Closed = true;
        public void Disconnect() { }
        public Task<CurveTuning> ReadTuningAsync(CancellationToken token) =>
            Task.FromResult(new CurveTuning("Offline fixture", new() { [0] = -10 }, new int[15], true, DateTime.Now));
        public Task<Sensors> ReadSensorsAsync(CancellationToken token) =>
            Task.FromResult(new Sensors(DateTime.Now, false, 100, [new(0, 0, 5000, 4999, 1.1, 60, "CCD", Load: 100)]));
    }

    internal static void Run(string? output)
    {
        string lang = L.Code;
        try
        {
            L.Init("zh-Hans");
            using var owner = new Form
            {
                StartPosition = FormStartPosition.Manual, Location = new Point(-15000, 0), ShowInTaskbar = false,
                AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(1420, 790), FormBorderStyle = FormBorderStyle.None
            };
            using var rail = new SideRail();
            using var history = new CoverageStore(null);
            rail.SetActivePage(0);
            rail.SetSpecs("AMD Ryzen 9 9950X3D", "2 CCD / 2 CCX / 16 PHY CORES", "DDR5 32 GB",
                "FCLK 2000 UCLK 3000 MHz", "Example Technology\nDesktop motherboard\nRev. 1",
                "UEFI 1000", "Discrete graphics processor\nIntegrated graphics\nDisplay adapter", "Windows 11");
            owner.Controls.Add(rail);
            var bar = rail.Plugins;
            var sources = new List<OfflineSource>();
            var windows = new StudioPluginWindows(owner, bar, history, () =>
            {
                var s = new OfflineSource();
                sources.Add(s);
                return s;
            }, () => ("Offline fixture", "实时采样"));

            owner.Show();
            MainForm.ScaleAllFonts(owner, 1f);
            var dpi = owner.DeviceDpi / 96f;
            if (dpi > 1) owner.Scale(new SizeF(dpi, dpi));
            owner.PerformLayout();
            Check.That(bar.Coverage.Visible && bar.Analyze.Visible && bar.Analyze.Right <= bar.Coverage.Left &&
                bar.Coverage.Right < rail.Width && bar.Height > 0, "two distinct buttons in the Studio sidebar");
            Check.That(bar.Analyze.Text == "曲线分析" && bar.Coverage.Text == "压测覆盖", "Chinese plugin labels");
            void Capture(string name)
            {
                if (string.IsNullOrEmpty(output)) return;
                Directory.CreateDirectory(output);
                using var b = new Bitmap(rail.Width, rail.Height);
                rail.DrawToBitmap(b, new Rectangle(Point.Empty, rail.Size));
                b.Save(Path.Combine(output, name + ".png"), ImageFormat.Png);
            }

            Capture("studio-plugins");
            Check.That(rail.Controls.OfType<Panel>().Single(c => c.Dock == DockStyle.Fill).Height > rail.Height * .4,
                "system overview retains space for wrapped motherboard and graphics labels");
            bar.Coverage.PerformClick();
            var coverage = owner.OwnedForms.OfType<CoverageForm>().Single();
            Check.That(coverage.Visible && owner.OwnedForms.Length == 1 && sources.Count == 0,
                "opening coverage directly does not create an analyzer or tuning connection");
            bar.Coverage.PerformClick();
            Check.That(owner.OwnedForms.Single() == coverage && coverage.Controls.OfType<Button>()
                .Single(b => b.Text == "记录外部压测").Enabled, "direct coverage uses host telemetry and one window");
            history.StartManual("Offline fixture", "External", DateTime.Now.AddSeconds(-1));
            Check.That(!bar.Coverage.Outline.IsEmpty, "sidebar reflects current capture");
            Capture("studio-plugins-recording");
            bar.Analyze.PerformClick();
            var analyzer = owner.OwnedForms.OfType<AnalyzerForm>().Single();
            windows.OpenAnalyzer();
            Application.DoEvents(); // Shown is posted by WinForms after Show returns.
            Check.That(sources.Count == 1 && owner.OwnedForms.Length == 2 && owner.OwnedForms.Contains(analyzer),
                "sidebar and Curve Shaper card reuse the same analyzer");
            Check.That(analyzer.Status == "实时采样", "embedded analyzer starts its own telemetry view");
            Check.That(history.Runs.Count == 0, "embedded analyzer does not collect the same sample twice");
            analyzer.ShowCoverage();
            Check.That(owner.OwnedForms.Length == 2 && !analyzer.OwnedForms.Any() && !coverage.IsDisposed,
                "analyzer shortcut reuses the independent coverage window");
            analyzer.Controls.OfType<Button>().Single(b => b.Text == "离线试算").PerformClick();
            analyzer.Close();
            Check.That(!coverage.IsDisposed && history.Current is { Manual: true } && sources.Single().Closed,
                "analyzer mode change or closure leaves external capture running");
            coverage.Close();
            Check.That(history.Busy && owner.OwnedForms.Length == 0, "closing both viewers leaves Studio capture running");
            history.Observe("Offline fixture", new Sensors(DateTime.Now, false, 100,
                [new(0, 0, 5100, null, null, 68, "CCD", Load: 100)]));
            bar.Coverage.PerformClick();
            var reopened = owner.OwnedForms.OfType<CoverageForm>().Single();
            Check.That(reopened.Controls.OfType<Button>().Any(b => b.Text == "结束记录"), "recording is accessible on reopen");
            var clear = reopened.Controls.OfType<Button>().Single(b => b.Text == "清空历史");
            Check.That(history.Runs.Count == 1 && !clear.Enabled, "cannot clear history while recording");
            reopened.Controls.OfType<Button>().Single(b => b.Text == "结束记录").PerformClick();
            Check.That(bar.Coverage.Outline.IsEmpty, "recording status clears");
            Check.That(clear.Enabled, "finished session enables clearing from the integrated window");
            reopened.BeginInvoke(new Action(() =>
            {
                var prompt = Application.OpenForms.OfType<CoverageClearDialog>().Single();
                prompt.Controls.OfType<Button>().Single(b => b.Text == "确认清空").PerformClick();
            }));
            clear.PerformClick();
            Check.That(!clear.Enabled && history.Runs.Count == 0 &&
                reopened.Controls.OfType<Button>().Any(b => b.Text.StartsWith("全部记录") && b.Text.Contains("0 次")),
                "clear resets the selected session and embedded map");
            bar.Analyze.PerformClick();
            reopened.Close();
            Check.That(owner.OwnedForms.Single() is AnalyzerForm && sources.Count == 2, "coverage closure leaves analyzer running");
            owner.Close();
            Check.That(sources.All(s => s.Closed), "owner close releases all plugin windows and sources");
        }
        finally { L.Init(lang); }
    }
}
