using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using ZenStates.Core;

namespace RyzenPboStudio;

/// <summary>Samples the SMU PM table at idle, with single-thread loads on the first and last core and with an all-core
/// load, and saves the min / median / max of every index to a CSV. Which indices move with the load tells what they
/// hold on a CPU whose table layout is unknown. Read-only: no SMU setting is written.</summary>
internal static class PmTableExport
{
    private const int Frames = 20;
    private const int FrameMs = 100;
    private const int SettleMs = 3000;
    private const int CooldownMs = 1000;   // lets the cores drop back to idle before the next phase

    internal sealed record Phase(string Name, string Desc, float[][] Frames);

    [DllImport("kernel32")]
    private static extern nint GetCurrentThread();

    [DllImport("kernel32")]
    private static extern nuint SetThreadAffinityMask(nint hThread, nuint mask);

    /// <summary>Takes about 35 seconds. Returns the path of the CSV written to the logs folder.</summary>
    public static string Run(MonitorView? monitor, CancellationToken ct)
    {
        monitor?.BeginQuiet();
        try
        {
            var cpu = RyzenSmu.SharedCpu;
            int logical = Math.Min(Environment.ProcessorCount, 64);
            int tpc = (int)Math.Max(1u, cpu.info.topology.threadsPerCore);
            int lastLogical = Math.Max(0, logical - tpc);   // first thread of the last core
            int lastCore = lastLogical / tpc;

            var phases = new List<Phase>
            {
                new("idle", "idle", Capture(cpu, ct)),
                new("load_core0", "scalar load on logical CPU 0", WithScalarLoad(cpu, 0, ct)),
                new($"load_core{lastCore}", $"scalar load on logical CPU {lastLogical}", WithScalarLoad(cpu, lastLogical, ct)),
                new("scb_core0", "Single Core Boost load on logical CPU 0", WithSyntheticLoad(cpu, new[] { 0 }, ct)),
                new($"scb_core{lastCore}", $"Single Core Boost load on logical CPU {lastLogical}", WithSyntheticLoad(cpu, new[] { lastLogical }, ct)),
                new("load_all", $"Single Core Boost load on all {logical} logical CPUs", WithSyntheticLoad(cpu, Enumerable.Range(0, logical), ct)),
            };

            string cpuTag = new(cpu.info.cpuName.Trim().Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
            string path = Workspace.NewLogPath($"PMTable_{cpuTag}", "csv");
            Directory.CreateDirectory(Workspace.LogsDir);
            File.WriteAllText(path, Header(cpu, phases) + Table(phases), new UTF8Encoding(true));
            return path;
        }
        finally { monitor?.EndQuiet(); }
    }

    private static void Wait(int ms, CancellationToken ct)
    {
        ct.WaitHandle.WaitOne(ms);
        ct.ThrowIfCancellationRequested();
    }

    private static float[][] Capture(Cpu cpu, CancellationToken ct)
    {
        var frames = new List<float[]>();
        for (int i = 0; i < Frames; i++)
        {
            lock (RyzenSmu.IoLock)
            {
                if (cpu.RefreshPowerTable() == SMU.Status.OK && cpu.powerTable?.Table is { Length: > 0 } t)
                    frames.Add((float[])t.Clone());
            }
            Wait(FrameMs, ct);
        }
        if (frames.Count == 0) throw new InvalidOperationException(L.T("Failed to read the PM table, cannot measure"));
        return frames.ToArray();
    }

    /// <summary>Captures while a scalar spin loop runs pinned to one logical CPU.</summary>
    private static float[][] WithScalarLoad(Cpu cpu, int logical, CancellationToken ct)
    {
        bool stop = false;
        var thread = new Thread(() =>
        {
            SetThreadAffinityMask(GetCurrentThread(), (nuint)(1UL << logical));
            double x = 1.0;
            while (!Volatile.Read(ref stop)) x = x * 1.0000001 + 1e-9;
            GC.KeepAlive(x);
        }) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "PmTableLoad" };
        thread.Start();
        float[][] frames;
        try
        {
            Wait(SettleMs, ct);
            frames = Capture(cpu, ct);
        }
        finally
        {
            Volatile.Write(ref stop, true);
            thread.Join();
        }
        Wait(CooldownMs, ct);
        return frames;
    }

    /// <summary>Captures while the Single Core Boost load runs pinned to each of the given logical CPUs.</summary>
    private static float[][] WithSyntheticLoad(Cpu cpu, IEnumerable<int> logicals, CancellationToken ct)
    {
        var loads = new List<SyntheticLoad>();
        float[][] frames;
        try
        {
            foreach (int l in logicals) loads.Add(new SyntheticLoad(1UL << l, SingleCoreBoost.LoadHeavyPct));
            Wait(SettleMs, ct);
            frames = Capture(cpu, ct);
        }
        finally
        {
            foreach (var l in loads) l.Dispose();
        }
        Wait(CooldownMs, ct);
        return frames;
    }

    private static string Header(Cpu cpu, List<Phase> phases)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        lock (RyzenSmu.IoLock)
        {
            var info = cpu.info;
            var topo = info.topology;
            uint v = cpu.smu.Version;
            sb.AppendLine($"# PmTableDump {DateTime.Now:yyyy-MM-dd HH:mm:ss}; AMD Ryzen PBO Studio {Application.ProductVersion}");
            sb.AppendLine($"# CPU: {info.cpuName}; CodeName {info.codeName}; Family {info.family}; CPUID 0x{info.cpuid:X}; " +
                          $"Stepping {info.stepping}; Patch 0x{info.patchLevel:X}");
            sb.AppendLine($"# SMU {(v >> 16) & 0xFF}.{(v >> 8) & 0xFF}.{v & 0xFF}; PM Table version 0x{cpu.smu.TableVersion:X}; " +
                          $"{phases[0].Frames[0].Length} floats; DRAM base 0x{cpu.powerTable.DramBaseAddress:X}");
            sb.AppendLine($"# Topology: ccds {topo.ccds}; ccxs {topo.ccxs}; coresPerCcx {topo.coresPerCcx}; cores {topo.cores}; " +
                          $"physicalCores {topo.physicalCores}; logicalCores {topo.logicalCores}; threadsPerCore {topo.threadsPerCore}; " +
                          $"ccdEnableMap 0x{topo.ccdEnableMap:X}; ccdDisableMap 0x{topo.ccdDisableMap:X}; " +
                          $"coreDisableMap [{string.Join(", ", (topo.coreDisableMap ?? Array.Empty<uint>()).Select(m => $"0x{m:X}"))}]");
            double? bclk = null;
            try { bclk = cpu.GetBclk(); } catch { }
            sb.AppendLine($"# BCLK: {bclk?.ToString("F2", inv) ?? "n/a"} MHz; FMax {RyzenSmu.ReadFMax()} MHz; OS logical CPUs {Environment.ProcessorCount}");
        }
        foreach (var p in phases)
            sb.AppendLine($"# {p.Name}: {p.Desc}; {p.Frames.Length} frames x {FrameMs} ms");
        return sb.ToString();
    }

    /// <summary>One row per index with the min, median and max of each phase.</summary>
    internal static string Table(List<Phase> phases)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder("index");
        foreach (var p in phases) sb.Append($",{p.Name}_min,{p.Name}_med,{p.Name}_max");
        sb.AppendLine();

        int len = phases.Min(p => p.Frames.Min(f => f.Length));
        for (int i = 0; i < len; i++)
        {
            sb.Append(i);
            foreach (var p in phases)
            {
                var v = p.Frames.Select(f => f[i]).OrderBy(x => x).ToArray();
                float med = v.Length % 2 == 1 ? v[v.Length / 2] : (v[v.Length / 2 - 1] + v[v.Length / 2]) / 2f;
                foreach (float x in new[] { v[0], med, v[^1] }) sb.Append(',').Append(x.ToString("G7", inv));
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }
}
