namespace RyzenPboStudio;

internal static class PmTableTests
{
    private static float[] Zen3()
    {
        var t = new float[96];
        t[0] = 270; t[2] = 160; t[8] = 190;
        t[4] = 90; t[5] = 42; t[10] = 1.45f;
        t[11] = t[32] = 1.125f;
        t[33] = 1.1f; t[34] = 10; t[35] = 11;
        return t;
    }

    private static float[] Zen4Or5(int rail)
    {
        var t = new float[96];
        t[2] = 150; t[8] = 108; t[10] = 95;
        t[19] = t[rail] = 1.2f;
        t[rail + 1] = 1.18f; t[rail + 2] = 10;
        t[20] = t[rail + 3] = 11.8f;
        t[rail + 15] = 160;
        return t;
    }

    public static void Run()
    {
        Zen3Readings();
        VermeerEdc();
        CezanneHeader();
        ColdCoreVid();
        FrequencySegments();
        PmTableSamples.Run();
        const uint v3 = 0x380805, v4 = 0x540104, v5 = 0x620205;
        var cache = new RyzenSmu.PtLayoutCache();
        var t = Zen3();
        var first = cache.Resolve(t, v3, 1)!;
        Check.That(RyzenSmu.ReadTableLimits(t, first) is { Ppt: 270, Tdc: 160, Edc: 190, Error: null },
                   "Zen3 limits do not require positive instantaneous currents");
        t[35] = 10; t[0] = 240;
        Check.That(new RyzenSmu.PtLayoutCache().Resolve(t, v3, 1) == null && cache.Resolve(t, v3, 1) == first
                   && RyzenSmu.ReadTableLimits(t, first).Ppt == 240, "warm layout survives TEL drift but reads a new PPT");
        t[8] = float.NaN;
        Check.That(RyzenSmu.ReadTableLimits(t, cache.Resolve(t, v3, 1)!) is
                   { Ppt: 240, Tdc: 160, Edc: null, Error: "invalid_data" }, "invalid EDC is isolated from PPT/TDC");
        Check.That(cache.Resolve(t, v3, 2) == null, "changed DRAM address discards old offsets");
        cache.Resolve(Zen3(), v3, 2);
        Check.That(cache.Resolve(t, v4, 2) == null, "changed PM version discards old offsets");
        cache.Resolve(Zen3(), v3, 2);
        Check.That(cache.Resolve(t[..8], v3, 2) == null, "truncated frame cannot reuse a longer layout");
        cache.Resolve(Zen3(), v3, 2);
        cache.Clear();
        Check.That(cache.Resolve(t, v3, 2) == null, "relocation clears offsets even if the address is unchanged");
        cache.Resolve(Zen3(), v3, 2);
        Check.That(cache.Resolve(new float[t.Length], v3, 2) == null, "missing structural markers invalidate cache");

        var desktop = Zen4Or5(46);
        desktop[19] = 0.88f;
        Check.That(cache.Resolve(desktop, v4, 3) == null, "one power mirror alone does not identify EDC");
        desktop[21] = desktop[54] = 4.39f;
        desktop[22] = desktop[59] = 4.06f;
        Check.That(cache.Resolve(desktop, v4, 3)?.EdcLimitIdx == 61, "Zen4 idle rail mirrors identify EDC despite VID drift");
        var mobile = Zen4Or5(47);
        mobile[0] = 115;
        var shifted = cache.Resolve(mobile, v4, 3)!;
        Check.That(shifted.EdcLimitIdx == 62 && RyzenSmu.ReadTableLimits(mobile, shifted) is
                   { Ppt: 150, Tdc: 108, Edc: 160 }, "mobile layout shift reprobes EDC and keeps fast PPT");
        var zen5 = Zen4Or5(48);
        zen5[2] = 999.0001f; zen5[8] = 1000.0001f; zen5[63] = 255;
        var modern = cache.Resolve(zen5, v5, 4)!;
        zen5[20] = 0;
        Check.That(cache.Resolve(zen5, v5, 4) == modern && RyzenSmu.ReadTableLimits(zen5, modern) is
                   { Ppt: 999, Tdc: 1000, Edc: 255 }, "Zen5 preserves unlocked limits when power telemetry drops out");
        Check.That(RyzenSmu.PtLimit(1) == 1 && new[] { 0, -1, 1001, float.PositiveInfinity, float.NaN }
                   .All(v => RyzenSmu.PtLimit(v) == null), "invalid or non-finite readings never become PBO targets");
    }

    private static void Zen3Readings()
    {
        const uint version = 0x380805;
        var t = Zen3();
        Array.Resize(ref t, 572);
        // VID and the product of telemetry voltage and current both differ at idle.
        t[32] = 0; t[40] = 0.84f; t[41] = 0.97f; t[42] = 2.2f;
        t[24] = t[43] = 2.73f; t[25] = t[47] = 14; t[13] = t[29] = 27;
        var cache = new RyzenSmu.PtLayoutCache();
        Check.That(cache.Resolve(t, version, 1) == null && cache.Resolve(t, version, 2) == null,
                   "weak matches cannot cross table addresses");
        t[47] = 0;
        Check.That(cache.Resolve(t, version, 2) == null, "missing SoC mirror interrupts confirmation");
        t[47] = 14;
        Check.That(cache.Resolve(t, version, 2) == null, "weak match restarts after a bad frame");
        cache.Clear();
        Check.That(cache.Resolve(t, version, 2) == null, "relocation clears pending matches");
        t[24] = t[43] = 3.45f;
        var lay = cache.Resolve(t, version, 2)!;
        Check.That(lay is { CpuVidIdx: 40, CpuTelIdx: 41 }, "two consistent rail locations with changing power");
        Check.That(cache.Resolve(t, 0x540104, 2) == null && cache.Resolve(t, 0x540104, 2) == null,
                   "Zen3 mirror tolerance cannot identify a Zen4 frame");

        t[5] = -5; t[17] = 4;
        Check.That(cache.Resolve(t, version, 2) == null && cache.Resolve(t, version, 2) == null,
                   "disagreeing cold package readings cannot establish a Vermeer header");
        t[17] = -4.875f;
        Check.That(cache.Resolve(t, version, 2) == null && cache.Resolve(t, version, 2)?.CpuVidIdx == 40,
                   "matching subzero readings allow Vermeer header confirmation");
        Check.That(lay.ReadTemperature(t, version, 0) == 0, "cold layout detection preserves temperature safeguards");

        t[5] = 89.7f; t[17] = 89.6f;
        Check.That(lay.ReadTemperature(t, version, 91) == 91 && lay.ReadTemperature(t, version, 88) == 88,
                   "keep valid SMN samples, including a peak above the configured limit");
        Check.That(lay.ReadTemperature(t, version, 35) == t[5] && lay.ReadTemperature(t, version, 0) == t[5],
                   "agreeing temperatures catch an implausibly low or missing SMN sample");
        t[17] = 40;
        Check.That(lay.ReadTemperature(t, version, 65) == 65 && lay.ReadTemperature(t, version, float.NaN) == 0,
                   "disagreeing temperatures require a valid SMN reading");
        t[5] = float.NaN;
        Check.That(lay.ReadTemperature(t, version, 0) == 40, "valid THM mirror survives a missing primary");

        var disabled = Enumerable.Range(0, 16).Select(i => i is 4 or 5 or 12 or 13).ToArray();
        t[8] = t[9] = t[21] = 105; t[3] = 25;
        Array.Fill(t, 1.1f, 188, 16); Array.Fill(t, 60f, 204, 16);
        Array.Fill(t, 4f, 252, 16); Array.Fill(t, 2f, 268, 16); Array.Fill(t, 50f, 284, 16);
        t[284 + 4] = float.NaN;
        lay.UpdateCoreSegments(t, 16, 100, version, 4950, disabled);
        Check.That(lay.ReadEdc(t, version, disabled) == (105f, (float?)null), "unconfirmed C0 cannot drive EDC");
        lay.UpdateCoreSegments(t, 16, 100, version, 4950, disabled);
        var (raw, estimate) = lay.ReadEdc(t, version, disabled);
        Check.That(raw == 105 && estimate == 52.5f && RyzenSmu.ReadTableLimits(t, lay).Edc == 105,
                   "estimate excludes disabled slots and cannot replace the raw reading or limit");
        t[3] = 63;
        Check.That(lay.ReadEdc(t, version, disabled).Estimate == 63, "estimated EDC cannot fall below TDC");
        t[9] = float.NaN;
        Check.That(lay.ReadEdc(t, version, disabled).Raw == 105, "Vermeer EDC mirror covers a missing reading");
        t[21] = 0;
        Check.That(lay.ReadEdc(t, version, disabled) == (0f, (float?)null), "no EDC fabricated from TDC alone");
    }

    private static void VermeerEdc()
    {
        foreach (var (version, slots, volt, avg) in new[]
        {
            (0x380804u, 16, 185, 143), (0x380805u, 16, 188, 146),
            (0x380904u, 8, 177, 143), (0x380905u, 8, 180, 146)
        })
        {
            string id = $"0x{version:X}";
            var t = Zen3();
            int freq = volt + 4 * slots, c0 = freq + 2 * slots;
            Array.Resize(ref t, c0 + slots);
            var disabled = Enumerable.Range(0, slots).Select(i => i % 8 is 2 or 3).ToArray();
            int active = disabled.Count(d => !d);
            var layout = new RyzenSmu.PtLayoutCache().Resolve(t, version, 1)!;
            t[3] = 10; t[8] = 140; t[9] = 100;
            t[avg] = active / 4f;
            Array.Fill(t, 1f, volt, slots);
            Array.Fill(t, 45f, volt + slots, slots);
            Array.Fill(t, 4f, freq, slots);
            Array.Fill(t, 2f, freq + slots, slots);
            Array.Fill(t, 50f, c0, slots);
            t[c0 + 2] = float.NaN;
            float? Estimate() => layout.ReadEdc(t, version, disabled).Estimate;
            // IDDMAX can look like a clock even when two adjacent blocks happen to agree.
            var wrong = (float[])t.Clone();
            Array.Fill(wrong, 7.1f, freq - slots, slots);
            Array.Fill(wrong, 3.7f, freq, slots);
            Array.Fill(wrong, 52f, freq + slots, slots);
            var probe = new RyzenSmu.PtLayout();
            for (int pass = 0; pass < 2; pass++)
                probe.UpdateCoreSegments(wrong, slots, 100, version, 0, disabled);
            Check.That(probe.PerCoreFreqIdx < 0, $"{id} #3: IDDMAX is never a clock when Fmax is missing");
            Array.Resize(ref wrong, freq + 10 * slots);
            Array.Fill(wrong, 0f, freq - slots, slots);
            Array.Fill(wrong, 7.1f, freq, slots);
            Array.Fill(wrong, 3.55f, freq + slots, slots);
            Array.Fill(wrong, 4.95f, freq + 9 * slots, slots);
            probe = new();
            for (int pass = 0; pass < 2; pass++)
                probe.UpdateCoreSegments(wrong, slots, 100, version, 0, disabled);
            Check.That(probe.PerCoreFreqIdx < 0, $"{id} PM clock limits reject coherent 7 GHz data without Fmax");
            layout.UpdateCoreSegments(t, slots, 100, version, 0, disabled);
            Check.That(Estimate() == 25, $"{id} AVG_CORE_COUNT uses enabled physical cores");
            layout.UpdateCoreSegments(t, slots, 100, version, 0, disabled);
            Check.That(Estimate() == 50, $"{id} valid C0 takes priority and skips masked slots");
            t[c0] = float.NaN;
            Check.That(Estimate() == 25, $"{id} bad active slot discards the whole C0 block");
            Array.Clear(t, c0, slots);
            Check.That(Estimate() == 25, $"{id} all-zero C0 uses the nonzero average");
            t[3] = 30;
            Check.That(Estimate() == 30, $"{id} TDC floor applies on fallback");
            t[c0] = 101;
            foreach (float bad in new[] { float.NaN, float.PositiveInfinity, -1f, 0f, active + 1f })
            {
                t[avg] = bad;
                Check.That(layout.ReadEdc(t, version, disabled) == (100f, (float?)null),
                           $"{id} invalid average {bad} leaves raw EDC unmarked");
            }
            t[avg] = active;
            Check.That(Estimate() == 100 && layout.ReadEdc(t[..avg], version, disabled).Estimate == null,
                       $"{id} maximum activity and truncated fallback");
            Check.That(layout.ReadEdc(t, version, new bool[24 - slots]).Estimate == null &&
                       layout.ReadEdc(t, version, Enumerable.Repeat(true, slots).ToArray()).Estimate == null,
                       $"{id} inconsistent or empty topology");
        }
    }

    private static void CezanneHeader()
    {
        const uint version = 0x400005;
        var cache = new RyzenSmu.PtLayoutCache();
        var t = new float[593];
        t[0] = 65; t[2] = 88; t[4] = 72; t[8] = 60; t[10] = 35;
        t[12] = 90; t[13] = 65; t[14] = 40; t[16] = 95; t[17] = 67; t[21] = 48;
        t[98] = 1.2f; t[99] = 1.1f; t[100] = 30; t[101] = t[34] = 33;
        Check.That(cache.Resolve(t, version, 1) == null, "Cezanne requires a second frame");
        var lay = cache.Resolve(t, version, 1)!;
        Check.That(lay is { ThmLimitIdx: 16, CpuVidIdx: 98, CpuTelIdx: 99 } &&
                   RyzenSmu.ReadTableLimits(t, lay) is { Ppt: 88, Tdc: 60, Edc: 90 },
                   "Cezanne reads fast PPT and CPU limits, not STAPM, slow PPT or SoC");
        Check.That(lay.ReadEdc(t, version, new bool[8]) == (65f, (float?)null)
                   && lay.ReadTemperature(t, version, 0) == 67, "Cezanne reads CPU EDC and temperature");
        t[13] = 0;
        Check.That(lay.ReadEdc(t, version, new bool[8]).Raw == 0, "SoC temperature cannot substitute for EDC");
        Check.That(cache.Resolve(t[..100], version, 1) == null, "incomplete Cezanne frame rejected");
        t[17] = -5;
        Check.That(cache.Resolve(t, version, 1) == null && cache.Resolve(t, version, 1)?.CpuVidIdx == 98,
                   "subzero Cezanne package temperature still requires two matching frames");
        cache.Clear();
        t[17] = 67;
        t[99] = float.NaN;
        Check.That(cache.Resolve(t, version, 1) == null && cache.Resolve(t, version, 1) == null,
                   "invalid Cezanne voltage cannot confirm the header");
    }

    private static void ColdCoreVid()
    {
        var t = new float[88];
        Array.Fill(t, 0.8f, 24, 8); // Idle power can look like a second VID block.
        Array.Fill(t, 1.13f, 32, 8);
        Array.Fill(t, 11.875f, 40, 8);
        Array.Fill(t, 5f, 56, 8);
        Array.Fill(t, 1.25f, 64, 8);
        Array.Fill(t, 25f, 72, 8);
        var layout = new RyzenSmu.PtLayout();
        void Read() => layout.UpdateCoreSegments(t, 8, 100, 0, 0, null);
        int Probe()
        {
            layout = new();
            Read();
            Read();
            return layout.PerCoreVoltIdx;
        }

        Read();
        Check.That(layout.PerCoreVoltIdx < 0, "one cold frame cannot publish an unconfirmed VID");
        t[40] = 5;
        t[47] = 22;
        Read();
        Check.That(layout is { PerCoreVoltIdx: 32, PerCoreFreqIdx: 56 },
                   "unknown layout uses matching blocks across mixed core temperatures");
        t[32] = float.NaN;
        Read();
        Read();
        Read();
        Check.That(layout is { PerCoreVoltIdx: < 0, PerCoreFreqIdx: 56 }, "missing VID does not discard valid clocks");
        t[32] = 1.13f;
        Read();
        Check.That(layout.PerCoreVoltIdx == 32, "valid readings recover at the confirmed offset");
        foreach (float subzero in new[] { -0.125f, -1f, -5f, -49f })
        {
            t[40] = subzero;
            Check.That(Probe() == 32 && layout.PerCoreFreqIdx == 56,
                       $"one core at {subzero} C still identifies VID and clocks from a fresh layout");
        }
        t[40] = -2; t[41] = 0;
        Check.That(Probe() == 32, "cores on both sides of freezing can include a zero crossing");
        t[41] = 11.875f;
        foreach (float bad in new[] { 0, -50, float.NaN, float.NegativeInfinity, float.PositiveInfinity, 116 })
        {
            t[40] = bad;
            Check.That(Probe() < 0, $"invalid core temperature {bad} cannot turn idle power into VID");
        }
        t[40] = -5;
        t[32] = 0;
        Check.That(Probe() < 0, "missing VID on an enabled slot rejects the candidate");
        t[32] = 1.13f;
        t[31] = 0;
        Array.Fill(t, 100f, 72, 8);
        Check.That(Probe() < 0, "cold cores with inconsistent C0 cannot use the voltage-only fallback");
        Array.Fill(t, 25f, 72, 8);
        Array.Resize(ref t, 79);
        Check.That(Probe() < 0, "cold VID requires a complete activity block");
        Array.Fill(t, 32f, 40, 8);
        t[40] = 33;
        Check.That(Probe() == 32, "a normal, distinct VID and temperature pair still works without clocks");
    }

    private static void FrequencySegments()
    {
        Check.That(RyzenSmu.CounterDelta(0, 1000) == 0 && RyzenSmu.CounterDelta(1000, 0) == 0
                   && RyzenSmu.CounterDelta(50, 45) == 0 && RyzenSmu.CounterDelta(12, 47) == 35,
                   "fallback requires a nonzero start and monotonic counters");
        var t = Zen3();
        Array.Resize(ref t, 320);
        var disabled = Enumerable.Range(0, 16).Select(k => k is 3 or 5 or 12 or 13).ToArray();
        Array.Fill(t, 1.1f, 188, 16);
        Array.Fill(t, 40f, 204, 16);
        Array.Fill(t, 3.7f, 252, 16);
        Array.Fill(t, 0.37f, 268, 16);
        Array.Fill(t, 10f, 284, 16);
        t[252 + 3] = float.NaN;
        var layout = new RyzenSmu.PtLayout();
        int Read(uint version = 0x380805, uint fmax = 4950, double bclk = 100)
        {
            layout.UpdateCoreSegments(t, 16, bclk, version, fmax, disabled);
            return layout.PerCoreFreqIdx;
        }

        foreach (float decoy in new[] { 7.1f, 4.8f })
        {
            Array.Fill(t, decoy, 236, 16);
            layout = new();
            Check.That(Read() < 0 && Read() == 252, $"#3: reject {decoy} before the actual frequency segment");
            layout = new();
            Check.That(Read(0, 0) < 0 && Read(0, 0) == 252, "unknown version and missing Fmax still use C0");
        }
        t[252] = float.NaN;
        Check.That(Read() < 0, "suppress even the first invalid frame");
        t[252] = 3.7f;
        Check.That(Read() == 252, "one transient preserves the confirmed offset");
        Array.Fill(t, 7.1f, 252, 16);
        Array.Fill(t, 0.71f, 268, 16);
        Check.That(Read() < 0 && Read() < 0 && Read() < 0, "Fmax rejects coherent but impossible clocks");
        Array.Fill(t, 0f, 236, 80);
        Array.Fill(t, 4.95f, 220, 16);
        Array.Fill(t, 5.94f, 236, 16);
        Array.Fill(t, 100f, 252, 16);
        Check.That(Read(bclk: 120) < 0 && Read(bclk: 120) == 220,
                   "recover at a different spacing and compare Fmax at reference BCLK");
        t[252] = 5;
        Check.That(Read(bclk: 120) == 220, "allow isolated C0 skew");
        Array.Fill(t, 5f, 252, 16);
        Check.That(Read(bclk: 120) < 0 && Read(bclk: 120) < 0, "reject widespread C0 mismatch");
        Array.Fill(t, 100f, 252, 16);
        Array.Fill(t, 4.95f, 268, 16);
        Array.Fill(t, 5.94f, 284, 16);
        Array.Fill(t, 100f, 300, 16);
        Check.That(Read(0, 0, 120) < 0 && Read(0, 0, 120) < 0, "ambiguous candidates stay unavailable");
        Check.That(Read(0x620205, 0, 120) < 0 && Read(0x620205, 0, 120) == 220,
                   "known Granite Ridge spacing breaks a tie");
        layout = new();
        Array.Fill(t, 93f, 252, 16);
        Check.That(Read(0x620205, 0, 120) < 0 && Read(0x620205, 0, 120) == 268,
                   "stronger evidence overrides the usual spacing");
        t[268] = float.PositiveInfinity;
        Check.That(Read(0, 0, 120) < 0 && Read(0, 0, 120) < 0 && Read(0, 0, 120) == 220,
                   "two bad frames drop a cached offset and allow another candidate to be confirmed");
        layout = new();
        Array.Resize(ref t, 251);
        Check.That(Read(bclk: 120) < 0 && Read(bclk: 120) < 0, "do not read a truncated C0 block");
    }
}
