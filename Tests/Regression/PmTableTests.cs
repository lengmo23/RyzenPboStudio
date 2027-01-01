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
        ClockTableOffsets();
        UnlistedAm5Offsets();
        MatisseHeader();
        MatisseCommands();
        Zen3Readings();
        Am4Edc();
        CezanneHeader();
        ApuHeader();
        Zen5ApuHeader();
        StrixHaloHeader();
        StrixHaloSlots();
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

    /// <summary>Float indices of the clocks and voltages ZenStates-Core reads for an exact table version.</summary>
    internal static (int Fclk, int Uclk, int Mclk, int Soc, int Vddp, int Misc) ClockOffsets(uint version)
    {
        const System.Reflection.BindingFlags any = (System.Reflection.BindingFlags)60;
        var tables = (System.Collections.IEnumerable)typeof(ZenStates.Core.PowerTable).GetField("PowerTables", any)!.GetValue(null)!;
        foreach (object def in tables)
        {
            int At(string name) => (int)def.GetType().GetField(name, any)!.GetValue(def)! is var at and >= 0 ? at / sizeof(float) : -1;
            if ((uint)def.GetType().GetField("tableVersion", any)!.GetValue(def)! == version)
                return (At("offsetFclk"), At("offsetUclk"), At("offsetMclk"), At("offsetVddcrSoc"), At("offsetCldoVddp"), At("offsetVddMisc"));
        }
        throw new InvalidOperationException($"0x{version:X6} is not listed");
    }

    private static void ClockTableOffsets()
    {
        // The rail is 15 floats before the EDC limit that SMUDebugTool lists for each version.
        foreach (var (version, rail) in new[]
        {
            (0x540000u, 27), (0x540001u, 27), (0x540100u, 27), (0x540101u, 27),
            (0x540002u, 40), (0x540003u, 40), (0x540102u, 40), (0x540103u, 40),
            (0x540004u, 46), (0x540005u, 46), (0x540104u, 46), (0x540105u, 46),
            (0x540108u, 47), (0x540208u, 47)
        })
        {
            var at = ClockOffsets(version);
            Check.That(at.Fclk == rail + 24 && at.Uclk == rail + 28 && at.Mclk == rail + 32
                       && at.Soc == rail + 6 && at.Misc == rail + 11, $"0x{version:X6} clocks and voltages follow the CPU rail");
        }
        Check.That(ClockOffsets(0x240803) == ClockOffsets(0x240903), "both Matisse tables share clock and voltage positions");
        foreach (uint version in new[] { 0x240803u, 0x240903u })
            Check.That(ClockOffsets(version) is { Fclk: 70, Uclk: 74, Mclk: 78 }, $"0x{version:X6} memory clocks");
        foreach (uint version in new[] { 0x380804u, 0x380805u, 0x380904u, 0x380905u })
            Check.That(ClockOffsets(version) is { Fclk: 74, Uclk: 78, Mclk: 82 }, $"0x{version:X6} memory clocks");
        foreach (uint version in new[] { 0x540003u, 0x540103u })
            Check.That(ClockOffsets(version).Vddp == 262, $"0x{version:X6} VDDP");
        Check.That(ClockOffsets(0x400005) == (82, 86, 90, 103, 565, -1), "Cezanne clocks and voltages");
        Check.That(ClockOffsets(0x450004) == (93, 97, 101, 114, 648, -1), "Rembrandt 0x450004 clocks and voltages");
        Check.That(ClockOffsets(0x450005) == (93, 97, 101, 114, 651, -1), "Rembrandt 0x450005 clocks and voltages");
        Check.That(ClockOffsets(0x000012) == (-1, -1, -1, -1, -1, -1), "unlisted Zen3 APUs have no shared clock or voltage offsets");
        foreach (var (version, vddp) in new[] { (0x4C0003u, 476), (0x4C0004u, 477), (0x4C0005u, 477), (0x4C0006u, 477), (0x4C0007u, 478) })
            Check.That(ClockOffsets(version).Vddp == vddp, $"0x{version:X6} VDDP");
        foreach (uint version in new[] { 0x5D0008u, 0x5D0009u })
            Check.That(ClockOffsets(version) is { Fclk: 144, Uclk: 150, Mclk: -1 }, $"0x{version:X6} clocks without MCLK");
        Check.That(ClockOffsets(0x64020C) is { Fclk: 170, Uclk: 176, Mclk: -1 }, "Strix Halo clocks without MCLK");
    }

    /// <summary>Float indices derived from the CPU rail for an unlisted AM5 version; -1 when absent.</summary>
    internal static (int Fclk, int Uclk, int Mclk, int Soc, int Vddp, int Misc) RailOffsets(uint version, float[] t, ref int rail)
    {
        const System.Reflection.BindingFlags any = (System.Reflection.BindingFlags)60;
        var follow = typeof(ZenStates.Core.PowerTable).GetMethod("FollowCpuRail", any)!;
        // Start from non-empty offsets so that anything left over from the generic definition is caught.
        var generic = typeof(ZenStates.Core.PowerTable).GetMethod("GetDefByVersion", any)!.Invoke(null, [version >> 16 == 0x62 ? 0x620u : 0x400u]);
        object?[] args = [generic, version, t, rail];
        object def = follow.Invoke(null, args)!;
        rail = (int)args[3]!;
        int At(string name) => (int)def.GetType().GetField(name, any)!.GetValue(def)! is var at and >= 0 ? at / sizeof(float) : -1;
        return (At("offsetFclk"), At("offsetUclk"), At("offsetMclk"), At("offsetVddcrSoc"), At("offsetCldoVddp"), At("offsetVddMisc"));
    }

    private static void UnlistedAm5Offsets()
    {
        const System.Reflection.BindingFlags any = (System.Reflection.BindingFlags)60;
        var unlisted = typeof(ZenStates.Core.PowerTable).GetMethod("IsUnlistedAm5", any)!;
        bool Unlisted(uint version) => (bool)unlisted.Invoke(null, [version])!;
        Check.That(Unlisted(0x540109) && Unlisted(0x620206), "new AM5 versions follow the CPU rail");
        Check.That(!new[] { 0x540108u, 0x540208u, 0x620205u, 0x240803u, 0x380906u, 0x4C000Au, 0x5C0404u, 0x730205u }.Any(Unlisted),
                   "listed versions and other platforms keep the offset list");

        foreach (var (version, gap) in new[] { (0x540109u, 24), (0x620206u, 23) })
        {
            string id = $"0x{version:X6}";
            const int rail = 52;
            var t = Zen4Or5(rail);
            t[rail + 6] = 1.2f; t[rail + 11] = 1.1f;
            t[rail + gap] = 2000; t[rail + gap + 4] = 3000; t[rail + gap + 8] = 3000;
            var expected = (rail + gap, rail + gap + 4, rail + gap + 8, rail + 6, -1, rail + 11);
            int found = -1;
            Check.That(RailOffsets(version, t, ref found) == expected && found == rail, $"{id} offsets move with the rail");
            t[rail + gap + 8] = 6000;
            Check.That(RailOffsets(version, t, ref found) == expected, $"{id} accepts MCLK at twice UCLK");
            t[19] = 0.9f;
            Check.That(RailOffsets(version, t, ref found) == expected && found == rail, $"{id} keeps the rail for a frame without mirrors");
            int none = -1;
            Check.That(RailOffsets(version, t, ref none) == (-1, -1, -1, -1, -1, -1), $"{id} shows nothing before the rail is found");
            t[rail + gap + 8] = 4100; t[rail + 11] = 55;
            Check.That(RailOffsets(version, t, ref found) == (-1, -1, -1, rail + 6, -1, -1), $"{id} hides implausible clocks and voltages");
            Check.That(RailOffsets(version, t[..(rail + 20)], ref found) == (-1, -1, -1, -1, -1, -1), $"{id} short table");
        }
    }

    private static void MatisseHeader()
    {
        foreach (var (version, rail, length) in new[] { (0x240803u, 40, 505), (0x240903u, 40, 326) })
        {
            string id = $"0x{version:X6}";
            var t = new float[length];
            t[0] = 142; t[1] = 60; t[2] = 95; t[3] = 30; t[4] = 95; t[5] = t[17] = 50; t[8] = 140; t[9] = 80;
            t[10] = 1.45f; t[11] = t[rail] = 1.1f;
            t[rail + 1] = 1.09f; t[rail + 2] = 30; t[24] = t[rail + 3] = 32.7f;
            t[25] = t[47] = 15; t[13] = t[29] = 60;
            var layout = new RyzenSmu.PtLayoutCache().Resolve(t, version, 1);
            Check.That(layout is { PptLimitIdx: 0, TdcLimitIdx: 2, ThmLimitIdx: 4, EdcLimitIdx: 8 }
                       && layout.CpuVidIdx == rail && layout.CpuTelIdx == rail + 1
                       && RyzenSmu.ReadTableLimits(t, layout) is { Ppt: 142, Tdc: 95, Edc: 140, Error: null }, $"{id} header under load");

            // At idle neither the VID mirror nor TEL * I = P holds.
            t[11] = 0.95f; t[rail + 1] = 0.9f; t[rail + 2] = 2;
            var cache = new RyzenSmu.PtLayoutCache();
            Check.That(cache.Resolve(t, version, 1) == null && cache.Resolve(t, version, 1)?.CpuVidIdx == rail,
                       $"{id} idle header needs two frames");
            t[24] = 31;
            cache = new();
            Check.That(cache.Resolve(t, version, 1) == null && cache.Resolve(t, version, 1) == null,
                       $"{id} idle header needs the CPU power mirror");
        }
    }

    private static void MatisseCommands()
    {
        var zen2 = new ZenStates.Core.SMUSettings.Zen2Settings();
        Check.That(zen2.Rsmu.SMU_MSG_GetDldoPsmMargin == 0 && zen2.Rsmu.SMU_MSG_SetDldoPsmMargin == 0
                   && zen2.Rsmu.SMU_MSG_SetAllDldoPsmMargin == 0 && zen2.Mp1Smu.SMU_MSG_SetDldoPsmMargin == 0
                   && zen2.Mp1Smu.SMU_MSG_SetAllDldoPsmMargin == 0, "Zen 2 has no Curve Optimizer command");
        Check.That(new[] { "ppt", "tdc", "edc", "scalar" }.All(name => RyzenSmu.SupportsPbo(zen2, name))
                   && !RyzenSmu.SupportsPbo(zen2, "fmax"), "Zen 2 keeps PPT, TDC, EDC and Scalar without Fmax");
        // Zen3Settings derives from Zen2Settings, so it has to set every CO command itself.
        var zen3 = new ZenStates.Core.SMUSettings.Zen3Settings();
        Check.That(zen3.Rsmu.SMU_MSG_SetDldoPsmMargin == 0xA && zen3.Rsmu.SMU_MSG_SetAllDldoPsmMargin == 0xB
                   && zen3.Rsmu.SMU_MSG_GetDldoPsmMargin == 0x7C && zen3.Mp1Smu.SMU_MSG_SetDldoPsmMargin == 0x35
                   && zen3.Mp1Smu.SMU_MSG_SetAllDldoPsmMargin == 0x36, "Zen 3 keeps its CO commands");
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

    private static void Am4Edc()
    {
        foreach (var (version, slots, volt, avg) in new[]
        {
            (0x240803u, 16, 163, 129), (0x240903u, 8, 155, 129),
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

    private static void ApuHeader()
    {
        // version, CPU rail, SoC rail, CPU power mirror, per-core voltage, length
        foreach (var (version, cpu, soc, mirror, volt, length) in new[]
        {
            (0x370000u, 95, 99, 34, 200, 545), (0x370003u, 97, 101, 34, 200, 562), (0x370005u, 97, 101, 34, 207, 560),
            (0x400004u, 98, 102, 34, 208, 593), (0x450004u, 109, 113, 39, 224, 681), (0x450005u, 109, 113, 39, 227, 684),
            (0x4C0007u, 109, 113, 39, 521, 704), (0x4C0008u, 105, 109, 39, 517, 700), (0x4C0009u, 105, 110, 39, 521, 704),
        })
        {
            string id = $"APU 0x{version:X6}";
            var cache = new RyzenSmu.PtLayoutCache();
            var t = new float[length];
            t[0] = 68; t[2] = t[4] = 80; t[3] = 18; t[6] = 45; t[8] = 65; t[9] = 20; t[10] = 15;
            t[12] = 140; t[13] = 36; t[14] = 20; t[16] = t[18] = t[20] = 90; t[17] = 55;
            t[cpu] = 0.795f; t[cpu + 1] = 0.785f; t[cpu + 2] = 20; t[cpu + 3] = t[mirror] = 15.7f;
            t[soc] = t[soc + 1] = 0.7f; t[soc + 2] = 1.6f; t[soc + 3] = t[mirror + 1] = 1.1f;
            for (int i = 1; i <= 4; i++) t[cpu - i] = 0.6f + i * 0.05f; // FCLK voltages precede the rails.
            var lay = cache.Resolve(t, version, 1);
            Check.That(lay != null && lay.CpuVidIdx == cpu && lay is { ThmLimitIdx: 16, FreqLimitIdx: < 0 } &&
                       lay.ReadCpuRail(t) == (0.795f, 0.785f) && lay.ReadEdc(t, version, new bool[8]) == (36f, (float?)null) &&
                       RyzenSmu.ReadTableLimits(t, lay) is { Ppt: 80, Tdc: 65, Edc: 140, Error: null },
                       $"{id} fast PPT, VDD limits and CPU rail");
            if (lay == null) continue;
            Array.Fill(t, 0.78f, volt, 8);
            Array.Fill(t, 52f, volt + 8, 8);
            Array.Fill(t, 3.47f, volt + 24, 8);  // IDDMAX resembles a clock.
            Array.Fill(t, 2.475f, volt + 32, 8);
            Array.Fill(t, 1.73f, volt + 40, 8);
            Array.Fill(t, 70f, volt + 48, 8);
            for (int pass = 0; pass < 2; pass++) lay.UpdateCoreSegments(t, 8, 100, version, 4750, null);
            Check.That(lay.PerCoreVoltIdx == volt && lay.PerCoreFreqIdx == volt + 32, $"{id} per-core segments");
            cache.Clear();
            t[mirror] = 15.6f;
            Check.That(cache.Resolve(t, version, 1) == null, $"{id} requires the CPU power mirror");
            t[mirror] = 15.7f; t[mirror + 1] = 0;
            Check.That(cache.Resolve(t, version, 1) == null, $"{id} requires the SoC power mirror");
        }
    }

    private static void Zen5ApuHeader()
    {
        // version, TDC, THM, EDC limit, EDC value
        foreach (var (version, tdc, thm, edc, current) in new[]
        {
            (0x5D0008u, 12, 16, 32, 37), (0x5D000Au, 12, 16, 32, 37), (0x5D000Bu, 12, 16, 28, 33), (0x5D000Cu, 14, 18, 30, 35),
            (0x650005u, 12, 16, 30, 35), (0x650007u, 12, 16, 28, 33), (0x650008u, 14, 18, 30, 35), (0x650009u, 14, 18, 34, 40),
            (0x65000Cu, 14, 18, 30, 36), (0x64010Cu, 12, 18, 36, 42), (0x64020Bu, 12, 18, 36, 42), (0x64020Du, 14, 20, 38, 44),
        })
        {
            string id = $"Zen5 APU 0x{version:X6}";
            const int rail = 172;
            var cache = new RyzenSmu.PtLayoutCache();
            var t = new float[850];
            t[2] = 85; t[3] = 9; t[tdc] = 70; t[tdc + 1] = 5;
            t[thm] = t[thm + 2] = 100; t[thm + 1] = 48;
            t[edc - 2] = 1.35f; t[edc - 1] = 0.96f; t[edc] = 140; t[current] = 80;
            var lay = cache.Resolve(t, version, 1);
            Check.That(lay != null && lay.ThmLimitIdx == thm && lay.TdcCurrentIdx == tdc + 1 && lay.ReadCpuRail(t) == null &&
                       lay.ReadCpuRail(t, 0) == null && lay.ReadEdc(t, version, new bool[8]) == (80f, (float?)null) &&
                       RyzenSmu.ReadTableLimits(t, lay) is { Ppt: 85, Tdc: 70, Edc: 140, Error: null }, $"{id} limits without a rail");

            t[rail] = 0.77f; t[rail + 1] = 0.86f; t[rail + 2] = 5; t[rail + 3] = 5.1f; t[rail + 4] = 50;
            t[rail + 5] = t[rail + 6] = 0.68f; t[rail + 7] = 1.1f; t[rail + 8] = t[46] = 0.85f; t[rail + 9] = 49;
            cache.Clear();
            lay = cache.Resolve(t, version, 1);
            Check.That(lay?.CpuVidIdx == rail && lay.ReadCpuRail(t) == (0.77f, 0.86f)
                       && lay.Ccd1VidIdx == (version >> 8 == 0x6402 ? rail - 5 : -1), $"{id} CPU rail");
            cache.Clear();
            t[edc - 2] = 0;
            Check.That(cache.Resolve(t, version, 1) == null, $"{id} requires the VID limit before EDC");
        }
        Check.That(new RyzenSmu.PtLayoutCache().Resolve(new float[850], 0x5D00FF, 1) == null, "unknown Strix version rejected");
    }

    private static void StrixHaloHeader()
    {
        const uint version = 0x64020C;
        var cache = new RyzenSmu.PtLayoutCache();
        var t = new float[1034];
        t[0] = 85; t[2] = 115; t[3] = 31; t[4] = 95;
        t[12] = 120; t[13] = 10; t[14] = 80; t[15] = 5; t[16] = 40;
        t[18] = t[20] = 97; t[19] = 45; t[21] = 59; t[719] = 59.625f;
        t[36] = 210; t[37] = 125; t[42] = 11.5f; t[43] = 22;
        t[35] = t[205] = 1.15f; t[206] = 1.14f; t[207] = 5; t[208] = 5.7f;
        t[55] = t[213] = 2.8f;
        var lay = cache.Resolve(t, version, 1);
        Check.That(lay is { CpuVidIdx: 205, CpuTelIdx: 206, PptCurrentIdx: 3, TdcCurrentIdx: 13 } &&
                   RyzenSmu.ReadTableLimits(t, lay) is { Ppt: 115, Tdc: 120, Edc: 210, Error: null },
                   "Strix Halo fast PPT and VDD limits with the second rail asleep");
        if (lay == null) return;
        Check.That(lay.ReadEdc(t, version, new bool[16]) == (11.5f, (float?)null),
                   "Strix Halo VDD EDC is six floats after its limit");
        Check.That(lay.ReadTemperature(t, version, 0) == t[719] && lay.ReadTemperature(t, version, 68) == 68,
                   "Strix Halo package temperature backs up a missing SMN reading");
        Check.That(lay.FreqLimitIdx == 66 && RyzenSmu.HtfCapIdx(version, 66) == 75 && RyzenSmu.HtfCapIdx(0x640107, 66) < 0,
                   "Strix Halo CCD0 frequency limit and HTFmax cap");
        bool Limiting(float limit, float htf, float power)
        {
            for (int i = 67; i <= 80; i++) t[i] = 5.15f;
            (t[66], t[75], t[78]) = (limit, htf, power);
            return RyzenSmu.IsHtfLimiting(t, 66, 75);
        }
        Check.That(Limiting(5.104f, 5.104f, 5.15f) && !Limiting(4.344f, 5.019f, 4.344f) && !Limiting(5.15f, 5.15f, 5.15f)
                   && !Limiting(4.841f, 5.15f, 5.15f), "Strix Halo HTFmax is told apart from a power limit and the idle limit");
        t[66] = 4.841f; t[81] = 5.05f;
        Check.That(lay.ReadFreqLimits(t) is { Limit: > 4840.9 and < 4841.1, Ccd1: > 5049.9 and < 5050.1 }, "CCD1 can be allowed more than CCD0");
        t[81] = 0;
        Check.That(lay.ReadFreqLimits(t) is { Limit: > 4840, Ccd1: 0 } && new RyzenSmu.PtLayout().ReadFreqLimits(t) == (0, 0),
                   "missing frequency limits read as zero");
        Check.That(lay.ReadCpuRail(t) == (1.15f, 1.14f) && lay.ReadCpuRail(t, 8) == null,
                   "a sleeping CCD cannot borrow the other CCD's supply");
        t[200] = 1.23f; t[201] = 1.12f;
        Check.That(lay.ReadCpuRail(t) == (1.23f, 1.12f) && lay.ReadCpuRail(t, 7) == (1.15f, 1.14f)
                   && lay.ReadCpuRail(t, 8) == (1.23f, 1.12f), "keep VID and TEL on the same rail");
        t[201] = float.NaN;
        Check.That(lay.ReadCpuRail(t) == (1.15f, 1.14f), "an invalid TEL cannot supply the peak VID");
        Array.Fill(t, 1.1f, 756, 16);
        Array.Fill(t, 55f, 772, 16);
        Array.Fill(t, 4f, 788, 16);
        Array.Fill(t, 2f, 804, 16);
        Array.Fill(t, 50f, 820, 16);
        void Sample() => lay.UpdateCoreSegments(t, 16, 100, version, 5150, null);
        Sample();
        Check.That(lay.PerCoreFreqIdx < 0, "one Strix Halo frame cannot establish clocks");
        Sample();
        Check.That(lay is { PerCoreVoltIdx: 756, PerCoreFreqIdx: 788 }, "Strix Halo per-core segments");
        t[803] = 7;
        Sample();
        Check.That(lay.PerCoreFreqIdx < 0, "an invalid clock on slot 15 suppresses the frame");
        Check.That(cache.Resolve(t[..^1], version, 1) == null && cache.Resolve(t, 0x64020A, 1) == null,
                   "Strix Halo requires the matching length and version");
        t[213] = 0;
        Check.That(cache.Resolve(t, version, 1) == null, "Strix Halo rejects a missing SoC power mirror");
        t[213] = t[55]; t[205] = float.NaN;
        Check.That(cache.Resolve(t, version, 1) == null, "Strix Halo rejects a bad primary voltage");
    }

    private static void StrixHaloSlots()
    {
        var topo = new ZenStates.Core.Cpu.CpuTopology { ccds = 2, physicalCores = 16, cores = 16, threadsPerCore = 2 };
        var os = Enumerable.Range(0, 32).Select(i => i / 2).ToArray();
        var captured = Enumerable.Range(0, 16).Select(i => (0xB9B8 & (1 << i)) != 0).ToArray();
        var disabled = (bool[])captured.Clone();
        foreach (var map in new int[]?[] { null, os[..24], new int[32] })
        {
            RyzenSmu.ReconcileStrixHaloSlots(topo, map, disabled);
            Check.That(disabled.SequenceEqual(captured), "missing or partial Windows topology keeps the fuse mask");
        }
        RyzenSmu.ReconcileStrixHaloSlots(topo with { cores = 12 }, os, disabled);
        Check.That(disabled.SequenceEqual(captured), "a reduced-core Strix Halo keeps disabled slots");
        RyzenSmu.ReconcileStrixHaloSlots(topo, os, disabled);
        Check.That(!disabled.Any(d => d), "16 Windows cores override the inconsistent 0xB8/0xB9 masks");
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
