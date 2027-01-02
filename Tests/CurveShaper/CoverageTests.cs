using System.Drawing.Imaging;
using System.IO.Pipes;
using System.Reflection;
using System.Text;
using System.Text.Json;
using RyzenPboStudio.CurveShaper;

internal static partial class Checks
{
    private static readonly DateTime CoverageStart = new(2027, 1, 1, 15, 0, 0, DateTimeKind.Local);
    private const string TestCpu = "合成 CPU";
    private static void Coverage()
    {
        Task.Run(PipeReplay).GetAwaiter().GetResult();
        CoverageClearing();
        Test(GridPoint.Frequency(5349.99) == 5300 && GridPoint.Frequency(5350) == 5400 &&
             GridPoint.Frequency(5449.99) == 5400 && GridPoint.Frequency(5450) == 5500, "MHz half-open bins");
        Test(GridPoint.Temperature(62.49) == 60 && GridPoint.Temperature(62.5) == 65 &&
             GridPoint.Temperature(67.5) == 70 && GridPoint.Temperature(-2.501) == -5, "temp half-open bins");
        Test(StudioPipe.ParseStage(default) == null &&
             StudioPipe.ParseStage(JsonSerializer.SerializeToElement(new { kind = "measure" })) == null,
             "measurements and idle sessions are not tests");
        var start = CoverageStart;
        var json = JsonSerializer.SerializeToElement(new
        {
            kind = "test", test = new
            {
                id = "test-1", current_test = "VT3", scope = "EACH", started_at = start, outcome = "running",
                events = new[] { new { kind = "core_error" } },
                core_stats = new { cores = new[] { new { core = 3, in_scope = true }, new { core = 0, in_scope = false } } }
            }
        });
        var stage = StudioPipe.ParseStage(json)!;
        Test(stage is { Cores: [3], Workload: "VT3", Running: true, Events: 1 }, "pipe current test scope");
        var restricted = StudioPipe.ParseStage(JsonSerializer.SerializeToElement(new
        {
            kind = "test", test = new { id = "a", outcome = "running", started_at = start, current_test = "BKT", scope = "EACH" }
        }));
        Test(restricted?.Cores is { Length: 0 }, "unknown scope does not mean all");
        var row = new Reading(3, 0, 5400, 5339, 1.2, 65, "CCD", Load: 50);
        var frame = new Sensors(start.AddSeconds(1), false, 108, [row, row with { Core = 0 }]);
        string temp = Path.Combine(Path.GetTempPath(), "Ryzen-coverage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            using var store = new CoverageStore(temp);
            store.Observe(TestCpu, frame);
            Test(!store.Busy && store.Runs.Count == 0, "idle load ignored");
            frame = frame with { Stress = stage };
            store.Observe(TestCpu, frame with { Stale = true });
            store.Observe(TestCpu, frame with { Time = start.AddMilliseconds(-5) });
            Test(!store.Busy, "pre-test and stale ignored");
            foreach (var invalid in new[] { row with { Load = 49.99 }, row with { Load = double.NaN },
                row with { Load = null }, row with { Load = 101 }, row with { ActualMHz = null }, row with { Temperature = null },
                row with { ActualMHz = double.PositiveInfinity }, row with { Temperature = double.NaN } })
                store.Observe(TestCpu, frame with { Cores = [invalid] });
            Test(store.Runs.Count == 0 && !Directory.EnumerateFiles(temp, "*.json").Any(), "no empty records");
            store.Observe(TestCpu, frame);
            store.Observe(TestCpu, frame);
            store.Observe(TestCpu, frame with { Time = start.AddMilliseconds(500) });
            var run = store.Runs.Single();
            Test(run.Bins is [{ Count: 1, Key.Core: 3, Key.Mhz: 5400, Key.Reference: 5000, Key.Celsius: 65 }],
                "scope, same-frame time and duplicate guard");
            using (var recovered = new CoverageStore(temp))
            {
                Test(recovered.Runs.Single() is { Outcome: "unknown" } && !recovered.Busy, "partial run recovered without a pass");
                Test(recovered.ClearHistory(new HashSet<Guid> { run.Id }) == 0 && recovered.Runs.Count == 1,
                    "another process protects its automatic checkpoint even while offline");
                recovered.Observe(TestCpu, frame);
                Test(recovered.Following && recovered.Current == null && Directory.EnumerateFiles(temp, "*.json").Count() == 1,
                    "a second instance cannot double count the active test");
            }
            store.Observe(TestCpu, frame with { Time = start.AddSeconds(3), Cores = [row with { ActualMHz = 5439, Temperature = 66 }] });
            Test(run.Bins is [{ Count: 2, LowMhz: 5400, HighMhz: 5439, HighTemp: 66 }], "measured extrema retained");
            store.Observe(TestCpu, frame with
            {
                Time = start.AddSeconds(7), Bclk = null, Stress = stage with { Workload = "BKT", Cores = [9], Events = 2 },
                Cores = [row, row with { Core = 9, Ccd = 1, ActualMHz = 6201, Temperature = -5, Sensor = "Tctl" }]
            });
            Test(run.Bins.Count == 2 && run.Events == 2, "new workload and scope, no mixing of cores");
            var actual = new CoverageMap(store.Runs, new(), false);
            var reference = new CoverageMap(store.Runs, new(), true);
            Test(actual is { Samples: 3, MaxMhz: 6200, MinTemp: -5 } && actual.Cells.Count == 2 &&
                actual.Cells.ContainsKey(new(6200, -5)) && !actual.Cells.ContainsKey(new(5400, -5)),
                "observed pairs only, no clamping or interpolation");
            Test(reference is { Samples: 2, MissingReference: 1 } && reference.Cells.ContainsKey(new(5000, 65)),
                "unknown BCLK is not assumed to be 100");
            Test(new CoverageMap(store.Runs, new(1), false).Samples == 1 &&
                new CoverageMap(store.Runs, new(0, 3), false, "VT3").Samples == 2 &&
                new CoverageMap(store.Runs, new(1, 3), false).Samples == 0, "CCD+core and workload filters");
            store.Observe(TestCpu, frame with { Stale = true, Stress = stage with { End = start.AddSeconds(9), Outcome = "core_error", Events = 2 } });
            Test(!store.Busy && run.Outcome == "core_error" && run.Bins.Count == 2, "whole test error, no stale bins");
            Test(actual.Csv().Split('\n', StringSplitOptions.RemoveEmptyEntries).All(s => s.Split(',').Length == 25) &&
                actual.Csv().Contains("core_error") && reference.Csv().Contains("reference"), "CSV columns and outcome");
            store.StartManual(TestCpu, "R23", start.AddSeconds(11));
            store.Observe(TestCpu, frame with { Stress = null });
            Test(store.Runs.Count == 1, "manual recording ignores previous monitor frame");
            var manual = frame with { Time = start.AddSeconds(13), Stress = null };
            store.Observe(TestCpu, manual);
            store.Stop(end: start.AddSeconds(14));
            Test(store.Runs.Count == 2 && store.Runs[0].Outcome == "manual" && store.Runs[0].Bins.Count == 2,
                "manual recording without claiming test outcome");
            File.WriteAllText(Path.Combine(temp, Guid.NewGuid().ToString("N") + ".json"), "{");
            using var read = new CoverageStore(temp);
            Test(read.Runs.Count == 2 && read.Skipped == 1 && read.Runs[1].Events == 2 &&
                new CoverageMap(read.Runs, new(), false).Samples == 5, "bad file isolated; records survive restart");
            CoverageCsv(read, frame);
        }
        finally
        {
            foreach (var f in Directory.EnumerateFiles(temp)) File.Delete(f);
            Directory.Delete(temp);
        }
    }

    private static async Task PipeReplay()
    {
        string name = "CurveShaper.Test." + Guid.NewGuid().ToString("N");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var ct = timeout.Token;
        using var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var pipe = new StudioPipe(name);
        using var store = new CoverageStore(null);
        async Task Serve()
        {
            await server.WaitForConnectionAsync(ct);
            using var reader = new StreamReader(server, Encoding.UTF8, false, 4096, true);
            using var writer = new StreamWriter(server, new UTF8Encoding(false), 4096, true) { AutoFlush = true };
            int n = 0;
            foreach (var expected in new[] { "hello", "get_status", "get_tuning", "get_monitor", "get_test_result",
                "get_monitor", "get_test_result", "get_monitor", "get_test_result", "get_monitor", "get_test_result" })
            {
                using var doc = JsonDocument.Parse((await reader.ReadLineAsync(ct))!);
                var req = doc.RootElement;
                if (req.GetProperty("method").GetString() != expected) throw new Exception("unexpected command in read-only replay");
                int id = req.GetProperty("id").GetInt32();
                if (expected == "get_monitor") n++;
                object result = expected switch
                {
                    "hello" => new { protocol = 1 },
                    "get_status" => new { cpu = new { name = TestCpu } },
                    "get_tuning" => new { co = Array.Empty<int>(), curve_shaper = new { supported = false } },
                    "get_monitor" => new
                    {
                        stale = false,
                        data = new { time = CoverageStart.AddSeconds(n), ccd_temp_c = new[] { 65.3, 79.4 }, bclk_mhz = 103.0,
                            cores = new[] { new { core = 1, ccd = 0, freq_mhz = 5400, load_percent = 99 },
                                new { core = 8, ccd = 1, freq_mhz = 5512, load_percent = 98 } } }
                    },
                    _ => new
                    {
                        kind = "test", test = new
                        {
                            id = "test-2", outcome = n == 4 ? "passed" : "running", started_at = CoverageStart.AddSeconds(2),
                            finished_at = n == 4 ? CoverageStart.AddSeconds(4) : (DateTime?)null,
                            current_test = n == 2 ? "VT3" : "SVT", scope = "CUSTOM", scope_cores = new[] { n == 2 ? 1 : 8 }
                        }
                    }
                };
                string reply = expected == "get_test_result" && n == 1
                    ? JsonSerializer.Serialize(new { id, ok = false, error = new { code = "not_found" } })
                    : JsonSerializer.Serialize(new { id, ok = true, result });
                await writer.WriteLineAsync(reply.AsMemory(), ct);
            }
        }
        var serve = Serve();
        var settings = await pipe.ReadTuningAsync(ct);
        for (int i = 0; i < 4; i++)
        {
            var sample = await pipe.ReadSensorsAsync(ct);
            store.Observe(settings.Cpu, sample);
            Test(store.Busy == (i is 1 or 2), "pipe lifecycle including no test found and finished");
        }
        await serve;
        Test(store.Runs.Single() is { Outcome: "passed", Bins: [{ Key.Core: 1, Key.Celsius: 65, Key.Workload: "VT3" },
            { Key.Core: 8, Key.Celsius: 80, Key.Workload: "SVT" }] }, "pipe captures only in-scope readings, no extra final frame");
    }

    private static void CoverageCsv(CoverageStore read, Sensors frame)
    {
        var settings = new CurveTuning("AMD Ryzen, test", new() { [3] = -1, [0] = 0 }, new int[15], true, frame.Time);
        var history = new SampleWindow();
        history.Add(new Scenario(Frame.Merge(settings, frame)), settings.Time);
        history.Add(new Scenario(Frame.Merge(settings, frame with { Time = frame.Time.AddSeconds(5),
            Cores = [frame.Cores[0], frame.Cores[1] with { Load = 12 }] })), settings.Time);
        static (CoverageRun Run, int Skipped) Load(string csv)
        {
            using var data = new MemoryStream(Encoding.UTF8.GetBytes(csv));
            return CoverageImport.Read(data, "OCCT");
        }
        var data = history.Csv();
        var imported = Load(data);
        Test(imported.Skipped == 1 && imported.Run.Bins.Sum(b => b.Count) == 3 &&
            imported.Run.Cpu == settings.Cpu, "monitor history CSV quotes, load threshold and counts");
        Test(read.Import(imported.Run) && !read.Import(Load(data).Run), "no duplicate import");
        foreach (string csv in new[] { "core,ccd,avg_mhz,max_temp\n1,0,5200,80\n",
            data.Replace("monitor", "offline"), data.Replace("实时采样", "采样已过期") })
        {
            bool rejected = false;
            try { Load(csv); } catch (InvalidDataException) { rejected = true; }
            Test(rejected, "do not import summary, offline or stale data");
        }
    }

    private static void RenderCoverage(string path)
    {
        // Only the UI regression fixture contains synthetic data. It never writes to user history.
        const string cpu = "演示数据   ·   16 核双 CCD   /   合成采样";
        using var store = new CoverageStore(null);
        using var chart = new CoverageForm(store, () => (cpu, "实时采样"))
        {
            StartPosition = FormStartPosition.Manual, Location = new Point(-15000, 0),
            ShowInTaskbar = false, ClientSize = new Size(1300, 830)
        };
        void Save(string file)
        {
            chart.Refresh();
            using var b = new Bitmap(chart.Width, chart.Height);
            chart.DrawToBitmap(b, new Rectangle(Point.Empty, chart.Size));
            b.Save(Path.Combine(path, file + ".png"), ImageFormat.Png);
        }
        void Click(string name) => chart.Controls.OfType<Button>().Single(b => b.Text == name).PerformClick();
        void Pin(Point point)
        {
            var click = typeof(CoverageForm).GetMethod("OnMouseDown", BindingFlags.NonPublic | BindingFlags.Instance)!;
            click.Invoke(chart, [new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0)]);
        }
        chart.Show();
        Save("coverage-empty");
        Test(!chart.Controls.OfType<Button>().Single(b => b.Text == "清空历史").Enabled, "no empty clear");
        chart.Hide();
        var rand = new Random(1416);
        for (int k = 0; k < 3; k++)
        {
            var start = CoverageStart.AddMinutes(k * 9);
            string load = new[] { "R23", "OCCT", "VT3" }[k];
            var stage = new StressStage($"test-{k}", load, start, "running", null, 0);
            if (k != 2) store.StartManual(cpu, load, start);
            for (int n = 0; n < 225; n++)
            {
                Reading[] rows = Enumerable.Range(0, 16).Select(c =>
                {
                    int ccd = c / 8;
                    double warmup = 1 - Math.Exp(-n / (16d + k * 7));
                    double temp = 44 + k * 3 + (27 + k * 4) * warmup + ccd * 4 + Math.Sin(n / 15d) * 3;
                    double mhz = 5672 - k * 235 - warmup * (175 + k * 48) + ccd * 102 + rand.Next(-82, 83);
                    return new Reading(c, ccd, Math.Round(mhz), null, null, Math.Round(temp, 1), "CCD", Load: 99.9);
                }).ToArray();
                store.Observe(cpu, new Sensors(start.AddSeconds(n), false, 104, rows, k == 2 ? stage : null));
            }
            if (k == 2) store.Finish(stage with { End = start.AddSeconds(226), Outcome = "passed" });
            else store.Stop(end: start.AddSeconds(226));
        }
        chart.Show();
        Click("实际频率");
        Click("显示次数");
        Click("显示勾选");
        Test(store.Runs.Count == 3 && new CoverageMap(store.Runs, new(), false).Samples == 10800,
            "synthetic replay exact counts");
        Save("coverage");
        Pin(new Point(78 + (int)((1300 - 439) * 18.5 / 25), 211 + (int)((830 - 303) * 14.5 / 21)));
        Save("coverage-detail");
        using (var export = chart.Snapshot())
            export.Save(Path.Combine(path, "coverage-export.png"), ImageFormat.Png);
        Click("显示次数");
        Save("coverage-counts");
        Click("参考频率");
        chart.ClientSize = new Size(990, 635);
        Save("coverage-small");
        Test(chart.Controls.OfType<Button>().Single(b => b.Text == "清空历史").Enabled, "history is clearable");
        using (var dialog = new CoverageClearDialog(cpu, 3, 3, 1)
            { StartPosition = FormStartPosition.Manual, Location = new Point(-15000, 0), ShowInTaskbar = false })
        {
            dialog.Show();
            Test(!dialog.AllCpus && !dialog.Controls.OfType<CheckBox>().Any(), "hide multi CPU choice for single CPU");
            using var b = new Bitmap(dialog.Width, dialog.Height);
            dialog.DrawToBitmap(b, new Rectangle(Point.Empty, dialog.Size));
            b.Save(Path.Combine(path, "coverage-confirm.png"), ImageFormat.Png);
            dialog.Close();
        }
        chart.Close();
    }
}
