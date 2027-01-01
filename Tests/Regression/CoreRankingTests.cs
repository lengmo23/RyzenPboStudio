using ZenStates.Core;
using static ZenStates.Core.Cpu;

namespace RyzenPboStudio;

internal static class CoreRankingTests
{
    public static void Run()
    {
        static CPUInfo CpuInfo(CodeName name, Family family, uint model, int package, uint count = 8) => new()
        {
            codeName = name, family = family, model = model, packageType = (PackageType)package,
            topology = new() { cores = count, ccds = count > 8 ? 2u : 1u, ccdEnableMap = count > 8 ? 3u : 1u }
        };

        var zen5 = CpuInfo(CodeName.GraniteRidge, Family.FAMILY_1AH, 0x44, 0, 16);
        var zen4 = CpuInfo(CodeName.Raphael, Family.FAMILY_19H, 0x61, 0);
        var zen3 = CpuInfo(CodeName.Vermeer, Family.FAMILY_19H, 0x21, 2, 12);
        var zen2 = CpuInfo(CodeName.Matisse, Family.FAMILY_17H, 0x71, 2);
        var rembrandt = CpuInfo(CodeName.Rembrandt, Family.FAMILY_19H, 0x44, 1);
        var dragon = CpuInfo(CodeName.DragonRange, Family.FAMILY_19H, 0x61, 1, 16);
        var halo = CpuInfo(CodeName.StrixHalo, Family.FAMILY_1AH, 0x70, 1, 16);
        var renoir = CpuInfo(CodeName.Renoir, Family.FAMILY_17H, 0x60, 2);
        var cezanne = CpuInfo(CodeName.Cezanne, Family.FAMILY_19H, 0x50, 2);
        var krackan = CpuInfo(CodeName.KrackanPoint, Family.FAMILY_1AH, 0x60, 1);
        var krackan2 = CpuInfo(CodeName.KrackanPoint2, Family.FAMILY_1AH, 0x68, 1);
        var tables = new (CPUInfo Cpu, uint[] Known, uint[] Unknown)[]
        {
            (zen2, [0x240903, 0x240802, 0x240803, 0x240902], [0x240703, 0x240804, 0x240904, 0x380905]),
            (zen3, [0x380805, 0x380804, 0x380904, 0x380905, 0x2D0803, 0x2D0903], [0x380705, 0x380906, 0x2D0008, 0x240803]),
            (zen4, [0x540104, 0x540100, 0x540101, 0x540102, 0x540103, 0x540105,
                    0x540000, 0x540001, 0x540002, 0x540003, 0x540004, 0x540005], [0x540006, 0x540106, 0x540108, 0x620105]),
            (dragon, [0x540208, 0x540108], [0x540104, 0x540107, 0x540209]),
            (zen5, [0x620205, 0x620105, 0x621101, 0x621102, 0x621201, 0x621202], [0x620206, 0x621103, 0x621203, 0x62FFFF, 0x540005]),
            (renoir, [0x370005, 0x370000, 0x370001, 0x370002, 0x370003], [0x370004, 0x370006, 0x400005]),
            (cezanne, [0x400005], [0x400004, 0x400006, 0x450005]),
            (rembrandt, [0x450005, 0x450004], [0x450003, 0x450006, 0x400005, 0x4C0006]),
            (krackan, [0x650004, 0x650005, 0x650006, 0x650007, 0x650008], [0x650003, 0x650009, 0x64020C]),
            (krackan2, [0x650005, 0x650006, 0x650007, 0x650008], [0x650004, 0x650009, 0x5D0009]),
            (halo, [0x64020C, 0x640207, 0x640208, 0x640209, 0x64020A, 0x64020D, 0x64020E,
                    0x640107, 0x640108, 0x640109, 0x64010A, 0x64010C, 0x64010D, 0x64010E],
                   [0x640106, 0x64010B, 0x64020B, 0x64020F, 0x650005])
        };
        uint[] interleaved = [0x10004, 3, 5, 0x10001, 0x10002, 6, 0, 0x10003, 0x10000, 1, 2, 0x10006, 4, 0x10005, 7, 0x10007];
        var queries = new List<(uint Command, uint Index)>();
        ResultCore[]? Replay(CPUInfo info, uint[] replies, int mask = 0, SMU? settings = null, uint? version = null)
        {
            queries.Clear();
            var disabled = Enumerable.Range(0, (int)info.topology.ccds * 8).Select(s => (mask & (1 << s)) != 0).ToArray();
            settings ??= GetMaintainedSettings.GetByType(info.codeName);
            uint saved = settings.TableVersion;
            try
            {
                settings.TableVersion = version ?? tables.First(t => t.Cpu.codeName == info.codeName).Known[0];
                return CoreRanking.Read(info, settings, disabled, (cmd, i) =>
                {
                    queries.Add((cmd, i));
                    return i < replies.Length ? replies[i] : null;
                });
            }
            finally { settings.TableVersion = saved; }
        }

        var cores = Replay(zen5, interleaved);
        Check.That(queries.SequenceEqual(Enumerable.Range(0, 16).Select(i => (0x5Cu, (uint)i))),
                   "9950X reads each position once in socket order");
        Check.That(cores is { Length: 16 } && cores[3] is { Rank: 1, Medal: 1 } && cores[5] is { Rank: 2, Medal: 2 }
                   && cores[12] is { Ccd: 1, Rank: 1, Medal: 1 } && cores[9] is { Rank: 2, Medal: 2 }
                   && cores[0] is { Rank: 4, Medal: 0 } && cores.Count(c => c.Medal != 0) == 4,
                   "9950X keeps one gold and one silver per CCD even when replies interleave");
        Check.That(Replay(zen5, interleaved.Select(v => v | 0x100).ToArray())?[12].Medal == 1,
                   "Granite Ridge packs the local ID in the low nibble of the core field");
        uint[] cppc = [220, 220, 200, 195, 190, 188, 185, 180, 205, 203, 201, 199, 197, 195, 193, 191];
        var old = ResultCore.Layout(Enumerable.Range(0, 16), 8, cppc);
        Check.That(old[0].Medal == 1 && old[1].Medal == 2 && old.Count(c => c.Medal != 0) == 2,
                   "CPPC fallback keeps a single pair of markers across both CCDs");
        if (cores != null)
        {
            using var panel = new CcdTilePanel(1, 8, old, cppc, new bool[16]) { Size = new Size(564, 178) };
            using var before = new Bitmap(panel.Width, panel.Height);
            using var after = new Bitmap(panel.Width, panel.Height);
            panel.DrawToBitmap(before, panel.ClientRectangle);
            panel.SetMedals(cores);
            panel.DrawToBitmap(after, panel.ClientRectangle);
            int Changed(Color color)
            {
                int count = 0;
                for (int y = 0; y < after.Height; y++)
                    for (int x = 0; x < after.Width; x++)
                        if (after.GetPixel(x, y).ToArgb() == color.ToArgb() && before.GetPixel(x, y).ToArgb() != color.ToArgb()) count++;
                return count;
            }
            Check.That(Changed(Theme.Gold) > 0 && Changed(Theme.Silver) > 0, "second CCD displays both new markers");
        }
        uint[] one = [6, 3, 2, 1, 4, 5, 7, 0];
        Check.That(Replay(zen4, one)?[6].Medal == 1 && queries.All(q => q.Command == 0x5C), "Raphael hardware order");
        var lone = zen4;
        lone.topology.ccdEnableMap = 2;
        Check.That(Replay(lone, one.Select(c => c | 0x10000).ToArray())?[6] is { Ccd: 0, Medal: 1 },
                   "a lone second physical CCD maps to the only visible CCD");
        Check.That(Replay(lone, [0x10006, 3, 2, 1, 4, 5, 7, 0]) == null,
                   "do not combine replies from two physical CCDs into one visible group");
        var partial = Replay(zen3, [6, 0x10004, 0x10000, 1, 0x10005, 5, 0x10006, 0, 0x10001, 2, 0x10007, 7], 0x0C18);
        Check.That(partial is { Length: 12 } && partial[4] is { Slot: 6, Medal: 1 } && partial[8] is { Slot: 12, Medal: 1 }
                   && queries.Count == 12 && queries.All(q => q.Command == 0x59), "5900X skips fused slots without renumbering");
        uint[] split = [0x102, 3, 0x100, 0, 2, 0x101, 1, 0x103];
        Check.That(Replay(zen2, split)?[6].Medal == 1 && queries.All(q => q.Command == 0x59), "Matisse includes the CCX field");
        Check.That(Replay(rembrandt, split)?[6].Medal == 1 && queries.All(q => q.Command == 0x0B), "Rembrandt uses the APU mailbox");
        Check.That(Replay(dragon, interleaved)?[12].Medal == 1 && queries.All(q => q.Command == 0x5C), "Dragon Range desktop mailbox");
        Check.That(Replay(halo, interleaved)?[9].Medal == 2 && queries.All(q => q.Command == 0x0B), "two Strix Halo groups");
        foreach (var apu in new[] { renoir, cezanne, krackan, krackan2 })
            Check.That(Replay(apu, one)?[3].Medal == 2 && queries.All(q => q.Command == 0x0B), $"{apu.codeName} APU order");

        foreach (var (info, known, unknown) in tables)
        {
            int mask = info.topology.cores == 12 ? 0x0C18 : 0;
            foreach (uint version in known)
            {
                Replay(info, [], mask, version: version);
                Check.That(queries.Count == 1, $"{info.codeName} 0x{version:X6} queries the first rank");
            }
            foreach (uint version in unknown.Append(0u).Append(uint.MaxValue))
                Check.That(Replay(info, interleaved, mask, version: version) == null && queries.Count == 0,
                           $"{info.codeName} 0x{version:X6} keeps CPPC without any rank query");
        }

        Check.That(Replay(zen5, interleaved[..15]) == null, "a missing last reply discards the entire order");
        Check.That(Replay(zen4, [6, 6, 2, 1, 4, 5, 7, 0]) == null, "duplicate core cannot hold both medals");
        Check.That(Replay(zen4, [8, .. one]) == null && queries.Count == 1, "invalid local core never spills into a second CCD");
        Check.That(Replay(zen5, [0x20000, .. interleaved]) == null, "out-of-range CCD discards the order");
        Check.That(Replay(zen5, [0x1000F, .. interleaved]) == null, "empty Granite Ridge entries are not core IDs");
        var badApu = rembrandt;
        badApu.topology = zen5.topology;
        Check.That(Replay(badApu, interleaved) == null && queries.Count == 0, "a single-group APU requires a matching topology");
        Check.That(Replay(zen3, [3], 0x0C18) == null, "a reply for a fused core invalidates all markers");
        Check.That(Replay(zen5, interleaved, 1) == null && queries.Count == 0, "inconsistent active count skips all requests");
        var mismatched = new ZenStates.Core.SMUSettings.Zen3Settings();
        mismatched.Rsmu.SMU_MSG_GetPerformanceData = 0x5C;
        Check.That(Replay(zen4, one, settings: mismatched) == null && queries.Count == 0,
                   "the command must also agree with the SMU generation");
        var wrongAddress = new ZenStates.Core.SMUSettings.Zen5Settings();
        wrongAddress.Rsmu.SMU_ADDR_ARG = 0x03B10A88;
        Check.That(Replay(zen5, interleaved, settings: wrongAddress) == null && queries.Count == 0,
                   "a wrong argument register prevents the whole read");
        var wrongModel = zen5;
        wrongModel.model = 0x70;
        Check.That(Replay(wrongModel, interleaved) == null && queries.Count == 0,
                   "the model must match the code name even on the same family");
        Check.That(Replay(zen4, one, settings: new ZenStates.Core.SMUSettings.Zen3Settings()) == null && queries.Count == 0,
                   "a mismatched mailbox map cannot issue a frequency command");
        Check.That(Replay(zen3, one, 0x0C18, new ZenStates.Core.SMUSettings.Zen4Settings()) == null && queries.Count == 0,
                   "a mismatched mailbox map cannot issue a temperature command");
        Check.That(Replay(rembrandt, one, settings: new ZenStates.Core.SMUSettings.Zen3Settings()) == null && queries.Count == 0,
                   "an APU query never goes to the desktop CO mailbox");
        Check.That(Replay(CpuInfo(CodeName.Mendocino, Family.FAMILY_17H, 0xA0, 1), one, version: 0x450005) == null && queries.Count == 0,
                   "a shared settings class alone does not enable ranking");
        foreach (var (apu, version) in new[]
        {
            (CpuInfo(CodeName.Renoir, Family.FAMILY_17H, 0x60, 0), 0x370005u), (CpuInfo(CodeName.Cezanne, Family.FAMILY_19H, 0x50, 0), 0x400005u),
            (CpuInfo(CodeName.Phoenix, Family.FAMILY_19H, 0x74, 1), 0x4C0006u), (CpuInfo(CodeName.StrixPoint, Family.FAMILY_1AH, 0x24, 1), 0x5D0009u),
        })
            Check.That(Replay(apu, one, version: version) == null && queries.Count == 0, $"{apu.codeName} unsupported package or core mapping");
    }
}
