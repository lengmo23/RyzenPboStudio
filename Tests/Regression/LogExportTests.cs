namespace RyzenPboStudio;

internal static class LogExportTests
{
    public static void Run()
    {
        var dir = Directory.CreateTempSubdirectory("RyzenPboLogs-");
        try
        {
            string At(string name) => Path.Combine(dir.FullName, name);
            string run = At("run_20261230_120000_000_5.log");
            File.WriteAllText(run, "current file");
            File.WriteAllText(At("run_20261230_110000_000_4.log"), "started only\r\n");
            File.WriteAllText(At("run_20261230_100000_000_3.log"), "started\r\ncrash C:\\Users\\Some Name\\tools\\yc.exe\r\n");
            File.WriteAllText(At("run_20261229_100000_000_2.log"), "started\r\nsecond\r\n");
            File.WriteAllText(At("run_20261228_100000_000_1.log"), "started\r\ntoo old\r\n");
            File.WriteAllText(At("y-cruncher_20261230_100000.log"), "engine\r\noutput\r\n");

            string text = Log.Compose("HEADER\r\n", "this session", dir.FullName, run);
            int[] order = new[] { "HEADER", "this session", "crash", "second" }.Select(s => text.IndexOf(s, StringComparison.Ordinal)).ToArray();
            Check.That(order[0] == 0 && order.Zip(order.Skip(1)).All(p => p.First < p.Second), "export order: header, session, latest earlier logs");
            Check.That(!text.Contains("current file") && !text.Contains("started only") && !text.Contains("too old") && !text.Contains("engine"),
                       "export skips the open file, start-only sessions and older logs");
            Check.That(!text.Contains("Some Name") && text.Contains(@"%USERPROFILE%\tools\yc.exe"), "export hides the Windows user name");
            Check.That(Log.Compose("H", "x", At("missing"), run).Contains('x'), "export works without a logs folder");

            using (File.Open(At("run_20261230_100000_000_3.log"), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                text = Log.Compose("", "x", dir.FullName, run);
                Check.That(text.Contains("second") && text.Contains("too old"), "export skips a locked log");
            }
        }
        finally { dir.Delete(true); }

        var grid = new int[5, 3];
        Check.That(!CsState.LogText(grid, true).Contains('\n') && CsState.LogText(grid, false).Contains("MAX"),
                   "zero CS is one line only when read back");
        for (int i = 0; i < 15; i++) grid[i / 3, i % 3] = -i - 1;
        string cs = CsState.LogText(grid, true);
        Check.That(cs.Split('\n').Length == 7 && Enumerable.Range(1, 15).All(v => cs.Contains($" -{v}")), "CS log lists all 15 values");
    }
}
