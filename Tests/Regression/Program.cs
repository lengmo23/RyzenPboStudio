namespace RyzenPboStudio;

internal static class Check
{
    private static int _passed, _failed;

    public static void That(bool condition, string name)
    {
        if (condition) _passed++;
        else
        {
            _failed++;
            Console.Error.WriteLine($"FAIL {name}");
        }
    }

    [STAThread]
    private static int Main()
    {
        RecoveryTests.Run();
        SafetyTests.Run();
        AlignmentTests.Run();
        StressTests.Run();
        ResultViewTests.Run();
        PboTests.Run();
        PmTableTests.Run();
        CoreRankingTests.Run();
        PboControlTests.Run();
        CppcLimitTests.Run();
        ProfileStoreTests.Run();
        LogExportTests.Run();
        UpdaterTests.Run();
        Console.WriteLine($"{_passed} passed, {_failed} failed");
        return _failed == 0 ? 0 : 1;
    }
}
