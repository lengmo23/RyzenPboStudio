using ZenStates.Core;
using static ZenStates.Core.Cpu;

namespace RyzenPboStudio;

internal static class CoreRanking
{
    // A generic monitoring layout cannot establish support for a ranking command.
    private static bool HasRankingTable(CodeName cpu, uint version) => cpu switch
    {
        CodeName.Matisse => version is 0x240802 or 0x240803 or 0x240902 or 0x240903,
        CodeName.Vermeer => version is 0x2D0803 or 0x2D0903 or 0x380804 or 0x380805 or 0x380904 or 0x380905,
        CodeName.Raphael => version is 0x540000 or 0x540001 or 0x540002 or 0x540003 or 0x540004 or 0x540005
                                     or 0x540100 or 0x540101 or 0x540102 or 0x540103 or 0x540104 or 0x540105,
        CodeName.DragonRange => version is 0x540108 or 0x540208,
        CodeName.GraniteRidge => version is 0x620105 or 0x620205 or 0x621101 or 0x621102 or 0x621201 or 0x621202,
        CodeName.Renoir => version is 0x370000 or 0x370001 or 0x370002 or 0x370003 or 0x370005,
        CodeName.Cezanne => version == 0x400005,
        CodeName.Rembrandt => version is 0x450004 or 0x450005,
        CodeName.KrackanPoint => version is 0x650004 or 0x650005 or 0x650006 or 0x650007 or 0x650008,
        CodeName.KrackanPoint2 => version is 0x650005 or 0x650006 or 0x650007 or 0x650008,
        CodeName.StrixHalo => version is 0x640107 or 0x640108 or 0x640109 or 0x64010A or 0x64010C or 0x64010D or 0x64010E
                                      or 0x640207 or 0x640208 or 0x640209 or 0x64020A or 0x64020C or 0x64020D or 0x64020E,
        _ => false
    };

    // Message IDs overlap tuning commands on other families. Never probe an alternative.
    private static uint Command(CPUInfo info, SMU smu)
    {
        if (!HasRankingTable(info.codeName, smu.TableVersion)) return 0;
        var r = smu.Rsmu;
        bool desktop = r.SMU_ADDR_MSG == 0x03B10524 && r.SMU_ADDR_RSP == 0x03B10570 && r.SMU_ADDR_ARG == 0x03B10A40;
        bool apu = r.SMU_ADDR_MSG == 0x03B10A20 && r.SMU_ADDR_RSP == 0x03B10A80 && r.SMU_ADDR_ARG == 0x03B10A88;
        return (info.codeName, info.family, info.model, (int)info.packageType, smu.SMU_TYPE) switch
        {
            (CodeName.Matisse, Family.FAMILY_17H, 0x71, 2, SMU.SmuType.TYPE_CPU2)
                or (CodeName.Vermeer, Family.FAMILY_19H, 0x21, 2, SMU.SmuType.TYPE_CPU3)
                when desktop && r.SMU_MSG_GetFastestCoreofSocket == 0x59 => 0x59,
            (CodeName.Raphael, Family.FAMILY_19H, 0x61, 0, SMU.SmuType.TYPE_CPU4)
                or (CodeName.DragonRange, Family.FAMILY_19H, 0x61, 1, SMU.SmuType.TYPE_CPU4)
                or (CodeName.GraniteRidge, Family.FAMILY_1AH, 0x44, 0 or 1, SMU.SmuType.TYPE_CPU4)
                when desktop && r.SMU_MSG_GetPerformanceData == 0x5C => 0x5C,
            (CodeName.Renoir, Family.FAMILY_17H, 0x60, 2, SMU.SmuType.TYPE_APU1)
                or (CodeName.Cezanne, Family.FAMILY_19H, 0x50, 2, SMU.SmuType.TYPE_APU1)
                when apu => 0x0B,
            (CodeName.Rembrandt, Family.FAMILY_19H, 0x44, 1 or 2 or 4 or 5, SMU.SmuType.TYPE_APU2)
                or (CodeName.KrackanPoint, Family.FAMILY_1AH, 0x60, 0 or 1, SMU.SmuType.TYPE_APU2)
                or (CodeName.KrackanPoint2, Family.FAMILY_1AH, 0x68, 0 or 1, SMU.SmuType.TYPE_APU2)
                or (CodeName.StrixHalo, Family.FAMILY_1AH, 0x70, 1, SMU.SmuType.TYPE_APU2)
                when apu && r.SMU_MSG_GetPerformanceData == 0x0B => 0x0B,
            _ => 0
        };
    }

    internal static ResultCore[]? Read(Cpu cpu, bool[] disabled)
    {
        try
        {
            var replies = new List<string>();
            ResultCore[]? order;
            lock (RyzenSmu.IoLock)
            {
                order = Read(cpu.info, cpu.smu, disabled, (command, index) =>
                {
                    uint[] args = [index];
                    var status = cpu.smu.SendRsmuCommand(command, ref args);
                    replies.Add(status == SMU.Status.OK ? $"0x{args[0]:X8}" : status.ToString());
                    return status == SMU.Status.OK ? args[0] : null;
                });
            }
            if (order == null && replies.Count != 0)
                Log.Write($"SMU OC · {cpu.info.codeName} · ARG0 [{string.Join(", ", replies)}]", "WARN");
            return order;
        }
        catch (Exception e)
        {
            Log.Write($"SMU OC · {e.Message}", "WARN");
            return null;
        }
    }

    internal static ResultCore[]? Read(CPUInfo info, SMU smu, bool[] disabled, Func<uint, uint, uint?> query)
    {
        uint command = Command(info, smu);
        var topo = info.topology;
        if (command == 0 || topo.ccds is not (1 or 2) || disabled.Length != topo.ccds * 8 ||
            topo.cores < 2 || topo.cores != disabled.Count(d => !d)) return null;
        if (command == 0x0B && info.codeName != CodeName.StrixHalo && topo.ccds != 1) return null;

        // ARG0 is a socket-wide rank, not a core mask. Preserve the reply order within each CCD.
        var ranks = new int[disabled.Length];
        var counts = new int[topo.ccds];
        for (uint i = 0; i < topo.cores; i++)
        {
            if (query(command, i) is not uint raw) return null;
            int ccd = (int)(raw >> 16 & 0xFF);
            // Granite Ridge uses four bits per position in the CCD list. 0xF is padding.
            int core = (int)(raw & (info.codeName == CodeName.GraniteRidge ? 0xFu : 0xFFu));
            if (info.codeName is CodeName.Matisse or CodeName.Renoir or CodeName.Cezanne or CodeName.Rembrandt)
            {
                if (info.codeName == CodeName.Matisse && core >= 4) return null;
                core += 4 * (int)(raw >> 8 & 0xFF);
                if (info.codeName != CodeName.Matisse) ccd = 0;
            }
            if (topo.ccds == 1 && topo.ccdEnableMap == 2)
            {
                if (ccd != 1) return null;
                ccd = 0;
            }
            int slot = ccd * 8 + core;
            if (core >= 8 || slot >= disabled.Length || disabled[slot] || ranks[slot] != 0) return null;
            ranks[slot] = ++counts[ccd];
        }

        return Enumerable.Range(0, ranks.Length).Where(s => ranks[s] > 0)
            .Select(s => new ResultCore(s, s / 8, ranks[s], ranks[s] <= 2 ? ranks[s] : 0)).ToArray();
    }
}
