using System.Text.Json;

namespace RyzenPboStudio;

internal static class ProfileStoreTests
{
    public static void Run()
    {
        var dir = Directory.CreateTempSubdirectory("RyzenPboProfiles-");
        try
        {
            string co = Path.Combine(dir.FullName, CoProfile.FileName);
            string cs = Path.Combine(dir.FullName, CsState.FileName);
            string journal = Path.Combine(dir.FullName, PboJournal.FileName);
            bool Save(int value) => ProfileStore.Save(
                new CoProfile { Offsets = [-value] }, new PboSnapshot { Ppt = 130 + value },
                new CsState { Margins = Enumerable.Repeat(-value, 15).ToList() }, dir.FullName);

            Check.That(Save(1), "save CO, CS and partial PBO together");
            Check.That(PboJournal.ReadLastSaved(journal) is { Reason: PboJournal.AiSave, Ppt: 131, Fmax: null },
                       "saved PBO may omit unsupported fields");
            var first = new[] { co, cs, journal }.Select(File.ReadAllText).ToArray();
            Check.That(!first[0].Contains("fmax") && !first[2].Contains("HasValues"), "legacy profile schema");
            Check.That(!ProfileStore.Save(new CoProfile(), null, null, dir.FullName)
                       && !ProfileStore.Save(new CoProfile { Offsets = [-4] }, new PboSnapshot(), null, dir.FullName)
                       && new[] { co, cs, journal }.Select(File.ReadAllText).SequenceEqual(first),
                       "incomplete inputs cannot overwrite a valid profile");

            foreach (string path in new[] { co, cs, journal })
            {
                using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
                    Check.That(!Save(2), $"locked {Path.GetFileName(path)} fails combined save");
                Check.That(new[] { co, cs, journal }.Select(File.ReadAllText).SequenceEqual(first),
                           "failed save preserves all three prior files");
                Check.That(dir.GetFiles().Length == 3, "save rollback removes temporary files");
            }
            File.Delete(co);
            using (File.Open(journal, FileMode.Open, FileAccess.Read, FileShare.None))
                Check.That(!Save(3), "failed journal append rolls back new CO");
            Check.That(!File.Exists(co) && File.ReadAllText(cs) == first[1], "restored absent CO and prior CS");
            Check.That(Save(4) && JsonSerializer.Deserialize<CoProfile>(File.ReadAllText(co))?.Offsets is [-4] &&
                       PboJournal.ReadLastSaved(journal)?.Ppt == 134 && dir.GetFiles().Length == 3,
                       "later success commits all files and removes backups");

            Check.That(PboJournal.Record(new PboSnapshot { Tdc = 160, Edc = 190 }, PboJournal.ManualApply, journal),
                       "manual profile saved");
            Check.That(PboJournal.Record(new PboSnapshot { Ppt = 270, Tdc = 160 }, PboJournal.ManualReadback, journal)
                       && PboJournal.ReadLast(journal) is { Ppt: 270, Tdc: 160, Edc: null }
                       && PboJournal.ReadLastSaved(journal) is { Ppt: null, Tdc: 160, Edc: 190 },
                       "partial readback affects recovery only and does not inherit missing fields");
            foreach (var reason in new[] { PboJournal.TestStart, PboJournal.AiApply, PboJournal.ManualReadback })
            {
                Check.That(PboJournal.Record(new PboSnapshot(), reason, journal)
                           && PboJournal.ReadLast(journal) is { HasValues: false } baseline && baseline.Reason == reason
                           && PboJournal.ReadLastSaved(journal)?.Edc == 190,
                           $"unread {reason} blocks stale recovery without changing startup");
            }
            Check.That(!PboJournal.Record(new PboSnapshot(), PboJournal.AiSave, journal)
                       && !PboJournal.Record(new PboSnapshot { Ppt = -1 }, PboJournal.ManualApply, journal),
                       "reject empty or invalid saved profiles");
            DurableIO.AppendLine(journal, """{"reason":"manual-apply","fmax":5650,"ppt":1000,"edc":999}""");
            DurableIO.AppendLine(journal, """{"reason":"manual-apply","ppt":0}""");
            DurableIO.AppendLine(journal, """{"reason":"ai-save","fmax":7001,"edc":120}""");
            DurableIO.AppendLine(journal, """{"reason":"ai-save","tdc":1001}""");
            DurableIO.AppendLine(journal, """{"reason":"unknown","ppt":151}""");
            DurableIO.AppendLine(journal, """{"reason":"manual-apply"}""");
            DurableIO.AppendLine(journal, "{}");
            File.AppendAllText(journal, "{\"ppt\":");
            Check.That(PboJournal.ReadLast(journal)?.Fmax == 5650 &&
                       PboJournal.ReadLastSaved(journal) is { Fmax: 5650, Ppt: 1000, Edc: 999, Tdc: null },
                       "both readers skip invalid tails and retain legacy partial records");
        }
        finally { dir.Delete(recursive: true); }
    }
}
