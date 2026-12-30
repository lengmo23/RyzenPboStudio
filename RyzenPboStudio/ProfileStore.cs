using System.Text.Json;

namespace RyzenPboStudio;

internal static class ProfileStore
{
    private static readonly object Sync = new();

    // Replace the JSON files first, keeping their originals until the final journal append is durable.
    public static bool Save(CoProfile? co, PboSnapshot? pbo, CsState? cs, string? directory = null)
    {
        if (co != null && co.Offsets is not { Count: > 0 } || pbo != null && !PboJournal.Valid(pbo, PboJournal.AiSave))
            return false;
        string folder = directory ?? Workspace.ProfilesDir;
        var changes = new List<(string Path, string? Backup)>();
        bool saved = false;
        lock (Sync)
        {
            try
            {
                saved = (co == null || Replace(CoProfile.FileName, co))
                     && (cs == null || Replace(CsState.FileName, cs))
                     && (pbo == null || PboJournal.Record(pbo, PboJournal.AiSave, Path.Combine(folder, PboJournal.FileName)));
            }
            finally
            {
                foreach (var (path, backup) in changes)
                {
                    try
                    {
                        if (!saved && backup != null) File.Move(backup, path, overwrite: true);
                        else if (!saved) File.Delete(path);
                        else if (backup != null) File.Delete(backup);
                    }
                    catch (Exception e)
                    {
                        // Preserve a backup if rollback itself was blocked.
                        Log.Write(L.F("Failed to save {0}: {1}", backup ?? path, e.Message), "WARN");
                    }
                }
            }
        }
        return saved;

        bool Replace(string name, object value)
        {
            string path = Path.Combine(folder, name);
            string? backup = File.Exists(path) ? path + "." + Guid.NewGuid().ToString("N") + ".bak" : null;
            try
            {
                DurableIO.WriteAllText(path, JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true }), backup);
                changes.Add((path, backup));
                return true;
            }
            catch (Exception e)
            {
                if (backup != null && File.Exists(backup)) changes.Add((path, backup));
                try { File.Delete(path + ".tmp"); } catch { }
                Log.Write(L.F("Failed to save {0}: {1}", name, e.Message), "WARN");
                return false;
            }
        }
    }
}
