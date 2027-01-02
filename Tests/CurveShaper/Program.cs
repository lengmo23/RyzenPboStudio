using System.Drawing.Imaging;
using System.Text.Json;
using RyzenPboStudio.CurveShaper;

internal static partial class Checks
{
    private static int _count;
    private static void Test(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
        _count++;
    }

    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Model();
        Input();
        Coverage();
        Lifecycle();
        if (args.Contains("--live")) Live().GetAwaiter().GetResult();
        var capture = args.FirstOrDefault(x => x.StartsWith("--render="));
        if (capture != null)
        {
            Render(capture[9..], args.Contains("--live"));
            RenderCoverage(capture[9..]);
        }
        Console.WriteLine($"Curve Shaper: {_count} assertions passed.");
    }

    private static void Model()
    {
        var ax = Axes.For("AMD Ryzen 9 9950X3D 16-Core Processor", 0);
        Test(ax.Valid && ax.Frequencies[3] == 5500 && Axes.For("9950X3D", 1).Frequencies[3] == 5700, "X3D CCD profiles");
        Test(Axes.For("9950X", 0).Frequencies[3] == 5700 && Axes.For("9950X", 1).Frequencies[3] == 5400, "X CCD profiles");
        Test(Axes.For("9950X3D2", 0).Origin == Axes.Generic && Axes.For("9800X3D", 1).Origin == Axes.Generic, "no implicit SKU match");
        Test(!(ax with { Temperatures = [0, 30, 30] }).Valid, "no zero spans");
        Test(!(ax with { Frequencies = [10, 2, 3, 4, double.NaN] }).Valid, "finite ascending anchors");
        var grid = Enumerable.Range(0, 15).Select(i => 3 * i - 25).ToArray();
        for (int i = 0; i < 5; i++)
        for (int j = 0; j < 3; j++)
            Test(CurveModel.At(ax, grid, -8, ax.Frequencies[i], ax.Temperatures[j], false).Equivalent == grid[3 * i + j] - 8,
                "exact intersection " + i + "," + j);
        var terms = new Part[4];
        var middle = CurveModel.At(ax, grid, -10, 3900, 15, false, terms);
        Test(terms.All(p => p.Weight == .25) && middle.Cs == -19 && middle.Equivalent == -29, "midpoint");
        var clamped = CurveModel.At(ax, grid, 3, 5800, 80, false);
        Test(!clamped.Extended && clamped.OutsideF && clamped.OutsideT && clamped.Cs == grid[14], "upper clamp");
        Test(CurveModel.At(ax, grid, 3, 2300, -20, true).Cs == grid[0], "lower clamp");
        var ext = CurveModel.At(ax, grid, 3, 5800, 60, true, terms);
        Test(ext.Extended && Math.Abs(ext.Cs - (grid[14] * 1.5 - grid[11] / 2.0)) < 1e-8, "extrapolation");
        Test(CurveModel.Reference(5250, 105) == 5000 && CurveModel.Reference(5250, 0) == null &&
            CurveModel.Reference(null, 100) == null, "BCLK conversion");
        var random = new Random(412);
        for (int i = 0; i < 1000; i++)
        {
            var e = CurveModel.At(ax, grid, -12, 2200 + random.Next(4000), random.Next(130) - 25, i % 2 == 0, terms);
            Test(Math.Abs(terms.Sum(x => x.Weight) - 1) < 1e-9 && Math.Abs(terms.Sum(x => x.Contribution) - 12 - e.Equivalent) < 1e-8, "weights");
            Test(e.Extended || terms.All(t => t.Weight >= 0 && t.Weight <= 1), "bounded weights");
        }
    }

    private static void Input()
    {
        var data = new float[480];
        data[333] = 62.5f;
        Test(PmTemperature.Read(data, 0x620205, 16, 0, 317, 349) == 62.5, "sample layout");
        Test(PmTemperature.Read(data, 0x620206, 16, 0, 317, 349) == null &&
             PmTemperature.Read(data, 0x620205, 16, 0, -1, 349) == null &&
             PmTemperature.Read(data, 0x620205, 16, 0, 317, 350) == null, "layout rejection");
        data[333] = float.NaN;
        Test(PmTemperature.Read(data, 0x620205, 16, 0, 317, 349) == null, "invalid temperature");
        var scenario = new Scenario(Frame.Exercise());
        var c = scenario.Freeze();
        c.Frame.Grid![0]++;
        Test(c.Frame.Grid[0] != scenario.Frame.Grid![0], "offline isolated");
        var serialized = c.ToJson();
        var copy = Scenario.FromJson(serialized);
        Test(copy.Frame.Grid!.SequenceEqual(c.Frame.Grid) && copy.Frame.Rows.SequenceEqual(c.Frame.Rows), "round trip");
        Test(c.Csv(true, "test", null).Split('\n', StringSplitOptions.RemoveEmptyEntries).All(s => s.Split(',').Length == 48), "CSV columns");
        var fixedPoint = c.Frame.Rows[0] with { MHz = 4200, Temperature = 50, Co = -20 };
        var pair = fixedPoint.Compare(c.Models[0], [0, 0, 0, 6, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], false);
        Test(pair == (-19d, -17d, 2d), "temperature sensitivity isolates the axis");
        try { Scenario.FromJson("{}"); Test(false, "invalid JSON accepted"); } catch (InvalidDataException) { _count++; }
        var cells = Enumerable.Range(0, 15).Reverse().Select(i => new { band = Axes.Bands[i / 3].ToLowerInvariant(), temp = Axes.Zones[i % 3], value = i - 7 });
        JsonElement Settings(bool ok, int count) => JsonSerializer.SerializeToElement(new
        {
            co = new[] { new { core = 8, co = -12, enabled = true }, new { core = 2, co = -30, enabled = false } },
            curve_shaper = new { readable = ok, supported = true, cells = cells.Take(count) }
        });
        var settings = StudioPipe.ParseTuning("9950X3D", Settings(true, 15));
        Test(settings.Grid?[0] == -7 && settings.Grid[14] == 7 && settings.Co.Count == 1, "reorder + disabled");
        Test(StudioPipe.ParseTuning("...", Settings(false, 15)).Grid == null &&
            StudioPipe.ParseTuning("...", Settings(true, 13)).Grid == null, "unreadable never defaulted to zero");
        var sensors = StudioPipe.ParseSensors(JsonSerializer.SerializeToElement(new
        {
            stale = true, data = new { time = DateTime.Now, ccd_temp_c = new double?[] { 52, null }, tctl_c = 63, bclk_mhz = 105,
                cores = new[] { new { core = 8, ccd = 1, freq_mhz = 5250, eff_freq_mhz = 3050 }, new { core = 0, ccd = 0, freq_mhz = 4200, eff_freq_mhz = 2000 } } }
        }));
        var snap = Frame.Merge(settings, sensors);
        Test(sensors.Stale && snap.Rows[1] is { Core: 8, Temperature: 63, Sensor: "Tctl", Co: -12, MHz: 5000 }, "align by slot + Tctl");
        Test(snap.Rows[0].Co == null && new Scenario(snap).Evaluate(snap.Rows[0], false) == null, "no invented CO");
        Test(new Scenario(snap with { Cpu = "unknown" }).Evaluate(snap.Rows[1], false) == null, "unknown SKU suppressed");
        var log = new SampleWindow();
        var current = new Scenario(snap);
        log.Add(current, settings.Time);
        log.Add(current, settings.Time);
        current.Models[1] = current.Models[1] with { Origin = "Changed" };
        Test(log.Count == 1 && !log.Csv().Contains("Changed"), "immutable snapshot, no duplicates");
        current.Update(snap with { Time = snap.Time.AddMinutes(2) });
        log.Add(current, settings.Time);
        Test(log.Csv().Split('\n', StringSplitOptions.RemoveEmptyEntries).Length == 5, "one CSV header");
        current.Update(snap with { Time = snap.Time.AddMinutes(6) });
        log.Add(current, settings.Time);
        Test(log.Count == 2, "expire old records");
    }

    private sealed class Fake : ICurveSource
    {
        public string Hint => "test";
        public bool Stale, Fail, Closed;
        public int Calls;
        public void Disconnect() { }
        public void Dispose() => Closed = true;
        public Task<CurveTuning> ReadTuningAsync(CancellationToken token) =>
            Task.FromResult(new CurveTuning("9950X3D", new() { [8] = -5 }, new int[15], true, DateTime.Now));
        public Task<Sensors> ReadSensorsAsync(CancellationToken token)
        {
            Calls++;
            if (Fail) throw new IOException();
            return Task.FromResult(new Sensors(DateTime.Now, Stale, 105, [new(8, 1, 4200, 1000, 1.1, 43, "CCD")]));
        }
    }

    private static void Lifecycle()
    {
        var fake = new Fake { Stale = true };
        using var ui = new AnalyzerForm(fake, false)
        {
            ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-15000, 0)
        };
        Exception? failure = null;
        ui.Shown += (_, _) => ui.BeginInvoke(() =>
        {
            try
            {
                Button Button(string name) => ui.Controls.OfType<Button>().Single(b => b.Text == name);
                void Refresh() => Button("刷新读回").PerformClick();
                Test(ui.Status == "采样已过期" && !Button("模型参数").Enabled, "initial stale frame not displayed");
                fake.Stale = false;
                Refresh();
                Test(ui.Status == "实时采样" && Button("模型参数").Enabled, "recover to fresh");
                Button("压测覆盖").PerformClick();
                var coverage = ui.OwnedForms.OfType<CoverageForm>().Single();
                Test(coverage.Controls.OfType<Button>().Single(b => b.Text == "记录外部压测").Enabled,
                    "external recording is available when connected");
                coverage.Close();
                Button("暂停").PerformClick();
                Test(ui.Status == "已暂停", "pause");
                Button("继续").PerformClick();
                Test(ui.Status == "实时采样", "resume");
                fake.Fail = true;
                Refresh();
                Test(ui.Status == "连接中断", "lost pipe");
                fake.Fail = false;
                Refresh();
                Test(ui.Status == "实时采样", "recover to fresh after disconnect");
                int before = fake.Calls;
                Button("离线试算").PerformClick();
                var frequency = ui.Controls.OfType<NumericUpDown>().Single(n => n.Maximum == 10000);
                Test(frequency.Value == 4000, "reference copied once");
                frequency.Value = 4321;
                Test(ui.Row?.MHz == 4321, "stepper updates working point");
                var tempEdit = ui.Controls.OfType<NumericUpDown>().Single(n => n.DecimalPlaces == 1).Controls.OfType<TextBox>().Single();
                tempEdit.Text = "-";
                Test(ui.Row?.Temperature == 43, "do not commit an incomplete sign");
                tempEdit.Text = 50.5m.ToString();
                Test(ui.Row?.Temperature == 50.5, "typed temperature propagated before validation");
                Button("热力图").PerformClick();
                Test(fake.Calls == before && ui.Status == "离线试算", "offline disconnected");
                Button("实时监控").PerformClick();
                Button("离线试算").PerformClick();
                Test(frequency.Value == 4321, "sandbox preserved");
                using var scenarioEditor = new EditorForm(new Scenario(Frame.Exercise()), Frame.Exercise().Rows[0], true, false, false, 1);
                scenarioEditor.Show(ui);
                var lowest = scenarioEditor.Controls.OfType<NumericUpDown>().First(n => n.Maximum == 10000);
                lowest.Value = 5000;
                Test(!scenarioEditor.Controls.OfType<Button>().Single(b => b.Text == "用于估算").Enabled, "invalid knots rejected");
                lowest.Value = 3600;
                Test(scenarioEditor.Controls.OfType<Button>().Single(b => b.Text == "用于估算").Enabled, "corrected knots accepted");
                scenarioEditor.Close();
            }
            catch (Exception ex) { failure = ex; }
            finally { ui.Close(); }
        });
        Application.Run(ui);
        if (failure != null) throw failure;
        Test(fake.Closed, "source disposed on close");
    }

    private static async Task Live()
    {
        using var pipe = new StudioPipe();
        using var cts = new CancellationTokenSource(12000);
        var settings = await pipe.ReadTuningAsync(cts.Token);
        var first = await pipe.ReadSensorsAsync(cts.Token);
        var s = new Scenario(Frame.Merge(settings, first));
        Console.WriteLine($"{settings.Cpu} • {first.Cores.Length} cores • {settings.Grid?.Length} cells • {first.Bclk} MHz • stale={first.Stale}");
        Test(first.Cores.Length > 0 && settings.Grid?.Length == 15 && !first.Stale, "Studio data");
        Test(s.Frame.Rows.All(r => s.Evaluate(r, false) != null), "all core estimates");
        await Task.Delay(1300);
        var second = await pipe.ReadSensorsAsync(cts.Token);
        Test(second.Time > first.Time, "fresh timestamp");
        Console.WriteLine($"Read-only Studio updates {first.Time:HH:mm:ss.fff} → {second.Time:HH:mm:ss.fff}");
    }

    private static void Render(string path, bool live)
    {
        Directory.CreateDirectory(path);
        void Save(Form window, string file)
        {
            window.Refresh();
            using var b = new Bitmap(window.Width, window.Height);
            window.DrawToBitmap(b, new Rectangle(Point.Empty, window.Size));
            b.Save(Path.Combine(path, file + ".png"), ImageFormat.Png);
        }
        using var form = new AnalyzerForm(new StudioPipe(), !live)
        {
            StartPosition = FormStartPosition.Manual, Location = new Point(-15000, 0),
            ShowInTaskbar = false, ClientSize = new Size(1280, 820)
        };
        Exception? failure = null;
        form.Shown += async (_, _) =>
        {
            try
            {
                await Task.Delay(live ? 1700 : 160);
                void Click(string name) => form.Controls.OfType<Button>().Single(b => b.Text == name).PerformClick();
                var edit = form.Controls.OfType<Button>().Single(b => b.Text == (live ? "模型参数" : "编辑 CS"));
                Test(edit.Enabled, "data on dashboard");
                Save(form, live ? "live" : "offline");
                if (live) { Click("暂停"); Click("离线试算"); }
                form.SelectCore(10);
                Click("2D 切片");
                Save(form, "slice");
                Click("热力图");
                form.ClientSize = new Size(1000, 625);
                Save(form, "heat-small");
                Click("3D 曲面");
                form.ClientSize = new Size(1280, 820);
                var scenario = new Scenario(Frame.Exercise());
                using var editor = new EditorForm(scenario, scenario.Frame.Rows[0], true, false, false, 1);
                editor.StartPosition = FormStartPosition.Manual;
                editor.Location = form.Location;
                editor.Show(form);
                Save(editor, "edit");
                editor.Close();
            }
            catch (Exception ex) { failure = ex; }
            finally { form.Close(); }
        };
        Application.Run(form);
        if (failure != null) throw failure;
    }
}
