using System.Text.Json;
using System.Text.Json.Serialization;

namespace RyzenPboStudio;

/// <summary>
/// Stores last applied CS margins when old BIOS versions return all-zero readback
/// despite successful writes, so refresh does not clear the editor.
/// </summary>
internal sealed class CsState
{
    /// <summary>Whether CS readback is unavailable on this BIOS.</summary>
    [JsonPropertyName("read_broken")] public bool ReadBroken { get; set; }

    /// <summary>Last applied margins flattened as tier * 3 + temperature column.</summary>
    [JsonPropertyName("margins")] public List<int> Margins { get; set; } = new();

    internal const string FileName = "cs_state.json";
    private static string FilePath => Path.Combine(Workspace.ProfilesDir, FileName);

    public bool HasMargins => Margins.Count >= 15;

    internal static bool? NeedsRestore(IReadOnlyList<int> saved, IReadOnlyList<int>? current, IReadOnlyList<int>? before = null)
    {
        if (current is not { Count: 15 } || saved.Count != 15) return null;
        return !current.SequenceEqual(saved) && (before == null || !current.SequenceEqual(before));
    }

    public static CsState Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<CsState>(File.ReadAllText(FilePath)) ?? new CsState();
        }
        catch (JsonException e)
        {
            // A power loss can leave an all-zero file; delete it to avoid repeated parse failures.
            Log.Write(L.F("CS backup state is corrupt and was discarded: {0}", e.Message), "WARN");
            try { File.Delete(FilePath); } catch { }
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to read the CS backup state: {0}", e.Message), "WARN");
        }
        return new CsState();
    }

    public bool Save() => ProfileStore.Save(null, null, this);

    /// <summary>Expands saved margins to a 5-by-3 grid, padding missing values with zero.</summary>
    public int[,] ToGrid()
    {
        var g = new int[5, 3];
        for (int t = 0; t < 5; t++)
            for (int c = 0; c < 3; c++)
            {
                int idx = t * 3 + c;
                if (idx < Margins.Count) g[t, c] = Margins[idx];
            }
        return g;
    }

    /// <summary>All 15 margins as a table for the log, or one line when the CPU reads back all zeros.</summary>
    internal static string LogText(int[,] g, bool readable)
    {
        if (readable && g.Cast<int>().All(v => v == 0)) return L.T("Curve Shaper off");
        string[] tiers = { "MIN", "LOW", "MED", "HIGH", "MAX" };
        // The timestamp shifts the first line, so the column header goes on its own line
        return (readable ? "Curve Shaper" : L.T("Curve Shaper (recorded values, cannot be read back)"))
            + $"\n{"",-6}{"LOW",6}{"MED",6}{"HIGH",6}" + string.Concat(
                Enumerable.Range(0, 5).Select(t => $"\n{tiers[t],-6}{g[t, 0],6}{g[t, 1],6}{g[t, 2],6}"));
    }

    /// <summary>Stores a 5-by-3 margin grid in flat order.</summary>
    public void FromGrid(int[,] g)
    {
        var list = new List<int>(15);
        for (int t = 0; t < 5; t++)
            for (int c = 0; c < 3; c++)
                list.Add(g[t, c]);
        Margins = list;
    }
}
