namespace RyzenPboStudio;

/// <summary>Names of the controls the MCP skills refer to, as this program shows them. AI looks up any other name in <see cref="L.FilePath"/>.</summary>
internal static class AiUiLabels
{
    private static readonly string[] Names =
    {
        "Settings", "MCP control", "Expert mode", "Close to tray",
        "PBO Tuning", "Stability Test", "Memory OC", "Run Log",
        "Voltage Alignment", "Sequential", "Apply PBO at startup",
        "Import", "Write to BIOS", "Interrupted test detected", "Let AI handle it",
        "Core stats", "Core errors", "Group steps", "CO history", "Chart", "Comparison", "Result table",
    };

    /// <summary>Empty in English, where the names are already the shown ones.</summary>
    public static Dictionary<string, string> Current() =>
        L.FilePath == null ? new() : Names.ToDictionary(n => n, L.T);
}
