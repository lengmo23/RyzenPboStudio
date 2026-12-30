using System.Globalization;
using System.Text.Json;

namespace RyzenPboStudio;

internal static class PmTableSamples
{
    public static void Run()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, "PMTableData"))) root = root.Parent;
        string dir = Path.Combine(root?.FullName ?? Environment.CurrentDirectory, "PMTableData");
        if (!Directory.Exists(dir) || !Directory.EnumerateFiles(dir, "PMTable_*").Any())
        {
            Console.WriteLine("Skipping local PM table samples (PMTableData unavailable).");
            return;
        }

        int samples = 0, active = 0;
        Replay("PMTable_7800X3D_restored_20260818.txt", 8, 301, 317);
        Replay("PMTable_7945HX_restored_20260818.txt", 16, 314, 346);
        Replay("PMTable_AMD_Ryzen_5_9600X_6_Core_Processor_20261101_170402.csv", 8, 309, 325, 0x620105, 0x30);
        Replay("PMTable_AMD_Ryzen_7_7700_8_Core_Processor_20261128_171653.csv", 8, 301, 317, 0x540104);
        Replay("PMTable_AMD_Ryzen_7_9800X3D_8_Core_Processor_20261101_162330.csv", 8, 309, 325, 0x620105);
        Replay("PMTable_AMD_Ryzen_7_9850X3D_8_Core_Processor_20261101_171932.csv", 8, 309, 325, 0x620105);
        Replay("PMTable_AMD_Ryzen_9_9950X_16_Core_Processor_20261101_171512.csv", 16, 317, 349, 0x620205);
        Replay("PMTable_AMD_Ryzen_9_9950X3D_16_Core_Processor_20261101_171312.csv", 16, 317, 349, 0x620205);
        Replay("PMTable_AMD_Ryzen_9_9950X3D_16_Core_Processor_20261230_144134.csv", 16, 317, 349, 0x620205, fmax: 5275);
        Replay("PMTable_AMD_Ryzen_9_5900X_12_Core_Processor_20261230_021531.csv", 16, 188, 252, 0x380805, 0x0C18, 4950);
        Replay("PMTable_AMD_Ryzen_9_5900X_12_Core_Processor_20261230_141758.csv", 16, 188, 252, 0x380805, 0x3030, 4950);
        Replay("PMTable_5700X_restored_20260820_151723.txt", 8, 180, 212, 0x380905);
        Replay("PMTable_5800X3D_restored_20260820_170026.txt", 8, 180, 212, 0x380905);
        Replay("PMTable_5800X3D_restored_20260820_175222.txt", 8, 180, 212, 0x380905);
        var captures = Path.Combine(dir, "5600X-0x380905");
        var idleCache = new RyzenSmu.PtLayoutCache();
        if (Directory.Exists(captures))
            foreach (var file in Directory.GetFiles(captures, "*.bin").Order())
            {
                byte[] bytes = File.ReadAllBytes(file);
                var t = new float[372];
                Check.That(bytes.Length == t.Length * sizeof(float), "5600X PM table length");
                if (bytes.Length != t.Length * sizeof(float)) continue;
                Buffer.BlockCopy(bytes, 0, t, 0, bytes.Length);
                if (Path.GetFileName(file).StartsWith("idle_"))
                {
                    var header = idleCache.Resolve(t, 0x380905, 1);
                    Check.That(Path.GetFileName(file) == "idle_01.bin" ? header == null : header?.CpuVidIdx == 40,
                               "5600X idle header confirmed across distinct captures");
                }
                Verify(Path.GetFileName(file), t, 8, 180, 212, 0x380905, 0x0C, 0);
            }
        Console.WriteLine($"PM table replay: {samples} samples, {active} active core readings");
        Check.That(samples == 58 && active == 580, "expected 38 CSV medians, 5 TXT snapshots and 15 binary frames");

        void Replay(string file, int slots, int volt, int freq, uint version = 0, int mask = 0, uint fmax = 0)
        {
            string path = Path.Combine(dir, file);
            if (!File.Exists(path))
            {
                Check.That(false, $"missing PM table sample {file}");
                return;
            }
            bool csv = file.EndsWith(".csv");
            var rows = File.ReadLines(path).Where(s => !s.StartsWith('#'))
                .Select(s => s.Split(csv ? ',' : '\t')).ToArray();
            // Per-index minima and maxima need not come from the same frame.
            for (int col = 1; col < rows[1].Length; col++)
            {
                if (csv && !rows[0][col].EndsWith("_med")) continue;
                string name = csv ? $"{file} {rows[0][col]}" : file;
                var t = rows.Skip(1).Select(row => float.Parse(row[col], CultureInfo.InvariantCulture)).ToArray();
                Verify(name, t, slots, volt, freq, version, mask, fmax);
            }
        }

        void Verify(string name, float[] t, int slots, int volt, int freq, uint version, int mask, uint fmax)
        {
            var disabled = Enumerable.Range(0, slots).Select(i => (mask & (1 << i)) != 0).ToArray();
            active += disabled.Count(d => !d);
            samples++;
            Check.That(Enumerable.Range(0, slots).All(i => (t[freq + i] > 0) == !disabled[i]), $"{name} active slots");
            var cache = new RyzenSmu.PtLayoutCache();
            var first = cache.Resolve(t, version, 1);
            var layout = first ?? cache.Resolve(t, version, 1);
            bool zen3 = version is 0x380805 or 0x380905;
            int rail = zen3 ? 40 : volt switch { 301 => 46, 314 => 47, _ => 48 };
            int edc = zen3 ? 8 : rail + 15;
            Check.That(layout?.CpuVidIdx == rail && layout.CpuTelIdx == rail + 1 &&
                       layout.EdcLimitIdx == edc && layout.EdcCurrentIdx == edc + 1 &&
                       layout.ThmLimitIdx == (zen3 ? 4 : 10) && (zen3 || first != null), $"{name} header");
            if (layout == null) return;
            var limits = RyzenSmu.ReadTableLimits(t, layout);
            Check.That(limits.Ppt == (int)Math.Round(t[zen3 ? 0 : 2]) && limits.Edc == (int)Math.Round(t[edc])
                       && limits.Tdc == (int)Math.Round(t[zen3 ? 2 : 8]), $"{name} PBO limits");
            var beforeC0 = layout.ReadEdc(t, version, disabled);
            for (int pass = 0; pass < 2; pass++)
                layout.UpdateCoreSegments(t, slots, 100, version, fmax, disabled);
            Check.That(layout.PerCoreVoltIdx == volt && layout.PerCoreFreqIdx == freq,
                       $"{name} expected VID/FREQ {volt}/{freq}, got {layout.PerCoreVoltIdx}/{layout.PerCoreFreqIdx}");
            var (raw, estimate) = layout.ReadEdc(t, version, disabled);
            float temperature = layout.ReadTemperature(t, version, 72);
            Check.That(raw == t[edc + 1] && (zen3 ? temperature >= 72 : temperature == 72),
                       $"{name} preserve raw current and a valid temperature peak");
            if (zen3)
            {
                var enabled = Enumerable.Range(0, slots).Where(i => !disabled[i]).ToArray();
                double activity = enabled.Average(i => (double)t[freq + 2 * slots + i]) / 100;
                double backup = Math.Max(t[3], raw * (double)t[146] / enabled.Length);
                Check.That(beforeC0.Raw == raw && beforeC0.Estimate is float early && Math.Abs(early - backup) < 0.001,
                           $"{name} EDC using AVG_CORE_COUNT before C0 confirmation");
                Check.That(estimate is float amps && Math.Abs(amps - Math.Max(t[3], raw * activity)) < 0.001,
                           $"{name} EDC using confirmed C0");
            }
            else Check.That(beforeC0 == (raw, (float?)null) && estimate == null, $"{name} raw EDC only");
            Check.That(layout.ReadTemperature(t, version, 0) == (zen3 ? t[5] : 0),
                       $"{name} temperature fallback restricted to Zen3");

            // Simulate a loaded interval so the report accepts this capture even for idle fixtures.
            var sample = new MonitorSnapshot(DateTime.UnixEpoch, [new(0, 0, 4000, 4000, 1, 100)], [],
                temperature, t[layout.ThmLimitIdx], null, limits.Ppt, t[layout.TdcCurrentIdx], limits.Tdc,
                Math.Round(raw, 1), limits.Edc, null, null, null, null, false, null, 100, null, null,
                estimate is float value ? Math.Round(value, 1) : null);
            var report = new TestReport("ai");
            report.BeginStats("VT3", null);
            report.AddSample(sample);
            report.AddSample(sample with { Time = sample.Time.AddSeconds(TestStats.WarmupSeconds) });
            var stage = JsonSerializer.SerializeToElement(report.AiResult(), AiProtocol.Json)
                .GetProperty("test").GetProperty("stats")[0];
            Check.That(stage.GetProperty("max_edc_a").GetDouble() == Math.Round(estimate ?? raw, 1) &&
                       stage.GetProperty("max_edc_raw_a").GetDouble() == Math.Round(raw, 1) &&
                       stage.GetProperty("max_edc_estimated").GetBoolean() == zen3 &&
                       stage.GetProperty("edc_limit_a").GetInt32() == limits.Edc, $"{name} MCP stage EDC");

            // Keep the captured clocks, power and distracting blocks intact, including masked slots.
            var copy = (float[])t.Clone();
            foreach (float temp in new[] { 12f, 5f, -5f, 0f })
            {
                for (int i = 0; i < slots; i++)
                    if (!disabled[i]) copy[volt + slots + i] = temp;
                var probe = new RyzenSmu.PtLayout();
                for (int pass = 0; pass < 2; pass++)
                    probe.UpdateCoreSegments(copy, slots, 100, version, fmax, disabled);
                var expected = temp != 0 ? (volt, freq) : (-1, -1);
                Check.That((probe.PerCoreVoltIdx, probe.PerCoreFreqIdx) == expected,
                           $"{name} at {temp} C expected {expected}, got {probe.PerCoreVoltIdx}/{probe.PerCoreFreqIdx}");
            }
        }
    }
}
