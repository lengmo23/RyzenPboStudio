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

        int samples = 0, active = 0, am5 = 0;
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
        Check.That(samples == 58 && active == 580, "expected 38 CSV medians, 5 TXT snapshots and 15 binary frames");
        const string halo = "PMTable_AMD_RYZEN_AI_MAX__395_w__Radeon_8060S_20261230_235752.csv";
        if (File.Exists(Path.Combine(dir, halo)))
        {
            Replay(halo, 16, 756, 788, 0x64020C, fmax: 5150);
            Check.That(samples == 64 && active == 676, "six Strix Halo phases with all 16 cores");
        }
        const string rembrandt = "PMTable_AMD_Ryzen_7_6800HS_with_Radeon_Graphics_20261231_054413.csv";
        if (File.Exists(Path.Combine(dir, rembrandt)))
        {
            int before = samples, beforeActive = active;
            Replay(rembrandt, 8, 227, 259, 0x450005, fmax: 4750);
            Replay(rembrandt, 8, 227, 259, 0x450005);
            Check.That(samples - before == 12 && active - beforeActive == 96, "six Rembrandt phases with and without Fmax");
        }
        // Dumps attached to RyzenAdj issues 255, 309, 392 and TuxTimings issue 10.
        string dumps = Path.Combine(dir, "RyzenAdj-dumps");
        if (Directory.Exists(dumps))
        {
            for (int i = 1; i <= 4; i++) ReplayApu($"4C0006_Z1Extreme_{i}", 0x4C0006, 109, 520, 552);
            ReplayApu("450005_6900HS", 0x450005, 109, 227, 259);
            // Twelve slots do not match the eight-slot topology, so no per-core block may be reported.
            foreach (string name in new[] { "5D0009_StrixPoint_1", "5D0009_StrixPoint_2", "5D0009_HXPRO370" })
                ReplayApu(name, 0x5D0009, 174, -1, -1);
            ReplayApu("5D0008_HX370_partial", 0x5D0008, 174, -1, -1);
        }
        // Public dumps from other machines. Sources are listed in that directory.
        string open = Path.Combine(dir, "opensource-dumps");
        if (Directory.Exists(open))
        {
            foreach (string name in new[] { "idle", "1Ta", "1Tb", "2Ta", "2Tb", "32Ta", "32Tb" })
                Verify($"3950X {name}", ReadBinary($"240803_3950X_{name}.bin"), 16, 163, 227, 0x240803, 0, 0);
            foreach (string name in new[] { "idle", "3threads", "allcore", "allcore_prime95" })
                Verify($"5600X 0x380904 {name}", ReadText($"380904_5600X_{name}.txt"), 8, 177, 209, 0x380904, 0x0C, 0);
            Verify("5600X 0x380905 idle", ReadText("380905_5600X_idle.txt"), 8, 180, 212, 0x380905, 0x0C, 0);
            // This 5600X has two CCDs with the first one fused off.
            Verify("5600X dual CCD", ReadText("380805_5600X_2CCD_partial.txt"), 16, 188, 252, 0x380805, 0x0CFF, 0);
            // Deep idle, boot or load transition frames: clocks, C0 or rail mirrors disagree, or the dump is cut short.
            // They may stay unidentified until the next frame, but must never yield another position.
            foreach (var (file, version, slots, rail, volt, freq, mask) in new[]
            {
                ("380905_5600X_8threads", 0x380905u, 8, 40, 180, 212, 0x0C), ("450005_6800U_1", 0x450005u, 8, 109, 227, 259, 0),
                ("450005_6800U_2", 0x450005u, 8, 109, 227, 259, 0), ("64020C_StrixHalo_1", 0x64020Cu, 16, 205, 756, 788, 0),
                ("64020C_StrixHalo_2", 0x64020Cu, 16, 205, 756, 788, 0)
            })
            {
                var t = ReadText(file + ".txt");
                if (version == 0x380905) CheckClocks(file, t, version, 1600, 1600, 1600);
                if (version == 0x450005) CheckClocks(file, t, version, 1600, 800, 800);
                if (version == 0x64020C) CheckClocks(file, t, version, 2000, 1000);
                var cache = new RyzenSmu.PtLayoutCache();
                var layout = cache.Resolve(t, version, 1) ?? cache.Resolve(t, version, 1);
                Check.That(layout == null ? version == 0x64020C : layout.CpuVidIdx == rail, $"{file} header");
                layout ??= new RyzenSmu.PtLayout();
                var disabled = Enumerable.Range(0, slots).Select(i => (mask & (1 << i)) != 0).ToArray();
                for (int pass = 0; pass < 3; pass++) layout.UpdateCoreSegments(t, slots, 100, version, 0, disabled);
                Check.That((layout.PerCoreVoltIdx == -1 || layout.PerCoreVoltIdx == volt) && (layout.PerCoreFreqIdx == -1 || layout.PerCoreFreqIdx == freq),
                           $"{file} wrong cores {layout.PerCoreVoltIdx}/{layout.PerCoreFreqIdx}");
            }
            var cezanne = new RyzenSmu.PtLayoutCache();
            var cezanneTable = ReadText("400005_Cezanne.txt")[..(0x944 / sizeof(float))];
            CheckClocks("Cezanne", cezanneTable, 0x400005, 1333, 800, 1600);
            cezanne.Resolve(cezanneTable, 0x400005, 1);
            Check.That(cezanne.Resolve(cezanneTable, 0x400005, 1) is { CpuVidIdx: 98, CpuTelIdx: 99 }, "Cezanne header");
            foreach (string name in new[] { "first", "last" })
            {
                var t = ReadBinary($"540208_8940HX_{name}.bin");
                var layout = new RyzenSmu.PtLayoutCache().Resolve(t, 0x540208, 1);
                Check.That(layout is { CpuVidIdx: 47, EdcLimitIdx: 62 }, $"8940HX {name} header");
                for (int pass = 0; pass < 2; pass++) layout?.UpdateCoreSegments(t, 16, 100, 0x540208, 0, null);
                Check.That(layout is { PerCoreVoltIdx: 314, PerCoreFreqIdx: 346 }, $"8940HX {name} cores");
                CheckRailOffsets($"8940HX {name}", t, 0x540208);
                var at = PmTableTests.ClockOffsets(0x540208);
                Check.That(t[at.Fclk] is > 1000 and < 2500 && t[at.Mclk] == 2600 && t[at.Soc] == t[layout!.CpuVidIdx + 6], $"8940HX {name} clocks");
            }
            foreach (string name in new[] { "first", "last" })
            {
                var t = ReadBinary($"540108_7745HX_{name}.bin");
                var layout = new RyzenSmu.PtLayoutCache().Resolve(t, 0x540108, 1);
                Check.That(layout is { CpuVidIdx: 47, EdcLimitIdx: 62, FreqLimitIdx: 275 }, $"7745HX {name} header");
                for (int pass = 0; pass < 2; pass++) layout?.UpdateCoreSegments(t, 8, 100, 0x540108, 0, null);
                Check.That(layout is { PerCoreVoltIdx: 306, PerCoreFreqIdx: 322 }, $"7745HX {name} cores");
                CheckRailOffsets($"7745HX {name}", t, 0x540108);
                var at = PmTableTests.ClockOffsets(0x540108);
                Check.That(t[at.Fclk] == 2000 && t[at.Uclk] == 2800 && t[at.Mclk] == 2800, $"7745HX {name} memory clocks");
                Check.That(t[at.Soc] == t[layout!.CpuVidIdx + 6] && Math.Abs(t[at.Vddp] - 0.947f) < 0.001f
                           && Math.Abs(t[at.Misc] - 1.105f) < 0.001f, $"7745HX {name} SoC, VDDP and MISC voltages");
            }
        }
        Console.WriteLine($"PM table replay: {samples} samples, {active} active core readings, {am5} AM5 rail checks");

        static void CheckClocks(string name, float[] t, uint version, float fclk, float uclk, float? mclk = null)
        {
            var at = PmTableTests.ClockOffsets(version);
            Check.That(t[at.Fclk] == fclk && t[at.Uclk] == uclk && (mclk == null ? at.Mclk == -1 : t[at.Mclk] == mclk),
                       $"{name} memory clocks");
            if (version is 0x450005 or 0x4C0006)
                Check.That(t[at.Vddp] is >= 0.6f and <= 1.2f, $"{name} VDDP");
        }

        // Treats an AM5 capture as an unlisted version: the rail must lead to the listed positions, without VDDP.
        void CheckRailOffsets(string name, float[] t, uint version)
        {
            int rail = -1;
            var derived = PmTableTests.RailOffsets(version | 0xFF, t, ref rail);
            Check.That(derived == PmTableTests.ClockOffsets(version) with { Vddp = -1 }, $"{name} clocks and voltages from the rail, got {derived}");
            am5++;
        }

        float[] ReadText(string name) => File.ReadLines(Path.Combine(open, name)).Skip(1)
            .Select(row => float.Parse(row.Split('\t')[1], CultureInfo.InvariantCulture)).ToArray();

        float[] ReadBinary(string name)
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(open, name));
            var t = new float[bytes.Length / sizeof(float)];
            Buffer.BlockCopy(bytes, 0, t, 0, bytes.Length);
            return t;
        }

        void ReplayApu(string name, uint version, int rail, int volt, int freq)
        {
            var t = File.ReadLines(Path.Combine(dumps, $"PMTable_{name}.txt")).Skip(1)
                .Select(s => float.Parse(s.Split('\t')[1], CultureInfo.InvariantCulture)).ToArray();
            if (version == 0x4C0006) CheckClocks(name, t, version, 1600, 800, 800);
            if (version == 0x450005) CheckClocks(name, t, version, 1800, 2400, 2400);
            if (version == 0x5D0008) CheckClocks(name, t, version, 1960, 937.5f);
            if (version == 0x5D0009) CheckClocks(name, t, version, 1960, 1400);
            var layout = new RyzenSmu.PtLayoutCache().Resolve(t, version, 1);
            var (tdc, edc) = rail == 174 ? (12, 32) : (8, 12);
            Check.That(layout?.CpuVidIdx == rail && layout.ThmLimitIdx == 16 && RyzenSmu.ReadTableLimits(t, layout) is { Error: null } lim
                       && lim.Tdc == (int)Math.Round(t[tdc]) && lim.Edc == (int)Math.Round(t[edc]), $"{name} header");
            for (int pass = 0; pass < 2; pass++) layout?.UpdateCoreSegments(t, 8, 100, version, 0, null);
            Check.That(layout?.PerCoreVoltIdx == volt && layout.PerCoreFreqIdx == freq,
                       $"{name} expected {volt}/{freq}, got {layout?.PerCoreVoltIdx}/{layout?.PerCoreFreqIdx}");
            if (version != 0x5D0009) return;
            for (int pass = 0; pass < 2; pass++) layout?.UpdateCoreSegments(t, 12, 100, version, 0, null);
            Check.That(layout is { PerCoreVoltIdx: 643, PerCoreFreqIdx: 667 },
                       $"{name} twelve slots, got {layout?.PerCoreVoltIdx}/{layout?.PerCoreFreqIdx}");
        }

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
            if (version == 0x240803) CheckClocks(name, t, version, 1800, 1800, 1800);
            if (version == 0x380805 && name == "5600X dual CCD") CheckClocks(name, t, version, 2033, 2033, 2033);
            if (version == 0x380904) CheckClocks(name, t, version, 1600, 1600, 1600);
            if (version == 0x380905 && name.EndsWith(".bin")) CheckClocks(name, t, version, 1800, 1600, 1600);
            if (version == 0x450005 && fmax != 0) CheckClocks(name, t, version, 1800, 1200, 2400);
            if (version == 0x64020C) CheckClocks(name, t, version, 2000, 1000);
            var disabled = Enumerable.Range(0, slots).Select(i => (mask & (1 << i)) != 0).ToArray();
            active += disabled.Count(d => !d);
            samples++;
            Check.That(Enumerable.Range(0, slots).All(i => (t[freq + i] > 0) == !disabled[i]), $"{name} active slots");
            var cache = new RyzenSmu.PtLayoutCache();
            var first = cache.Resolve(t, version, 1);
            var layout = first ?? cache.Resolve(t, version, 1);
            bool am4 = version is 0x240803 or 0x380805 or 0x380904 or 0x380905;
            bool strixHalo = version == 0x64020C;
            int rail = volt switch { 163 or 177 or 180 or 188 => 40, 301 => 46, 314 => 47, 227 => 109, 756 => 205, _ => 48 };
            var (tdc, thm, edc, current) = version switch
            {
                0x240803 or 0x380805 or 0x380904 or 0x380905 => (2, 4, 8, 9),
                0x64020C => (12, 18, 36, 42),
                0x450005 => (8, 16, 12, 13),
                _ => (8, 10, rail + 15, rail + 16)
            };
            Check.That(layout?.CpuVidIdx == rail && layout.CpuTelIdx == rail + 1 &&
                       layout.EdcLimitIdx == edc && layout.EdcCurrentIdx == current &&
                       layout.ThmLimitIdx == thm && (am4 || first != null), $"{name} header");
            if (layout == null) return;
            if (rail is 46 or 47 or 48)
                CheckRailOffsets(name, t, version != 0 ? version : rail == 46 ? 0x540104u : 0x540208u);
            var limits = RyzenSmu.ReadTableLimits(t, layout);
            Check.That(limits.Ppt == (int)Math.Round(t[am4 ? 0 : 2]) && limits.Edc == (int)Math.Round(t[edc])
                       && limits.Tdc == (int)Math.Round(t[tdc]), $"{name} PBO limits");
            var beforeC0 = layout.ReadEdc(t, version, disabled);
            for (int pass = 0; pass < 2; pass++)
                layout.UpdateCoreSegments(t, slots, 100, version, fmax, disabled);
            Check.That(layout.PerCoreVoltIdx == volt && layout.PerCoreFreqIdx == freq,
                       $"{name} expected VID/FREQ {volt}/{freq}, got {layout.PerCoreVoltIdx}/{layout.PerCoreFreqIdx}");
            if (strixHalo)
            {
                // Each CCD stays at or below its own limit and its busy cores run at it.
                foreach (var (ccd, limit) in new[] { (0, 66), (1, 81) })
                    for (int i = ccd * 8; i < ccd * 8 + 8; i++)
                        Check.That(t[freq + i] <= t[limit] + 0.01f && (t[freq + 2 * slots + i] < 100 || t[limit] - t[freq + i] < 0.01f),
                                   $"{name} slot {i} stays at or below its CCD limit");
                Check.That(layout.ReadFreqLimits(t) == (t[66] * 1000.0, t[81] * 1000.0), $"{name} frequency limit per CCD");
                int peak = name.EndsWith("core15_med") ? 200 : 205;
                Check.That(layout.ReadCpuRail(t) == (t[peak], t[peak + 1]), $"{name} peak VID and paired TEL");
                if (name.Contains("_core"))
                {
                    int slot = peak == 200 ? 15 : 0;
                    Check.That(layout.ReadCpuRail(t, slot) == (t[peak], t[peak + 1]) &&
                               t[volt - slots + slot] > 3 && t[freq + slots + slot] > 4.7f &&
                               t[freq + 2 * slots + slot] == 100, $"{name} loaded core power, effective clock and C0");
                }
            }
            var (raw, estimate) = layout.ReadEdc(t, version, disabled);
            float temperature = layout.ReadTemperature(t, version, 72);
            Check.That(raw == t[current] && (am4 ? temperature >= 72 : temperature == 72),
                       $"{name} preserve raw current and a valid temperature peak");
            if (am4)
            {
                var enabled = Enumerable.Range(0, slots).Where(i => !disabled[i]).ToArray();
                double activity = enabled.Average(i => (double)t[freq + 2 * slots + i]) / 100;
                double backup = Math.Max(t[3], raw * (double)t[version switch { 0x240803 => 129, 0x380904 => 143, _ => 146 }] / enabled.Length);
                Check.That(beforeC0.Raw == raw && beforeC0.Estimate is float early && Math.Abs(early - backup) < 0.001,
                           $"{name} EDC using AVG_CORE_COUNT before C0 confirmation");
                Check.That(estimate is float amps && Math.Abs(amps - Math.Max(t[3], raw * activity)) < 0.001,
                           $"{name} EDC using confirmed C0");
            }
            else Check.That(beforeC0 == (raw, (float?)null) && estimate == null, $"{name} raw EDC only");
            Check.That(layout.ReadTemperature(t, version, 0) == (am4 ? t[5] : strixHalo ? t[719] : 0),
                       $"{name} temperature fallback");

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
                       stage.GetProperty("max_edc_estimated").GetBoolean() == am4 &&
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
