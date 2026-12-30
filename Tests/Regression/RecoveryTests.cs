using System.Text;
using System.Text.Json;

namespace RyzenPboStudio;

internal static class RecoveryTests
{
    public static void Run()
    {
        foreach (var mode in new[] { "VT3", "SEQ", "COMBO", "YC018" })
        {
            var state = new TestState { TestMode = mode, SingleRounds = 100, AutoAdjust = false };
            var saved = JsonSerializer.Serialize(state);
            var loaded = JsonSerializer.Deserialize<TestState>(saved)!;
            Check.That(loaded.ResumeSettings(true, 10) == (false, 100), $"{mode} keeps manual mode and rounds");
        }
        var legacy = JsonSerializer.Deserialize<TestState>("""{"test_mode":"VT3"}""")!;
        Check.That(legacy.ResumeSettings(false, 7) == (false, 7), "older files retain current selections");
        foreach (string history in new[] { "false", "[]", """{"Start":"?"}""",
            """{"Start":"2026-01-01","Initial":[-20],"Incidents":[{"Round":1,"Event":{"Kind":"core_error","Cores":[0],"CoChanges":[null]}}]}""" })
        {
            var restored = JsonSerializer.Deserialize<TestState>(
                """{"auto_adjust":false,"single_rounds":100,"test_scope":"CUSTOM","scope_cores":[0],"offsets":[-20],"core_history":""" + history + "}")!;
            Check.That(restored.ResumeSettings(true, 10) == (false, 100) && restored is { TestScope: "CUSTOM", ScopeCores: [0], Offsets: [-20] },
                       "damaged optional history preserves the recovery plan");
            var report = new TestReport("resume");
            report.BeginCores(restored.Offsets, restored.CoreHistory);
            Check.That(report.CoreSnapshot().ForCore(0) is { Current: -20, Errors: 0 }, "invalid event cannot break paint or MCP");
        }
        Check.That(new TestState { SingleRounds = 0, AutoAdjust = true }.ResumeSettings(false, 7) == (true, 7),
                   "invalid rounds cannot skip the run");

        string path = Path.GetTempFileName();
        try
        {
            const string first = """{"offsets":[-20]}""";
            const string next = """{"offsets":[-10],"reason":"manual-takeover"}""";
            DurableIO.AppendLine(path, first);
            DurableIO.AppendLine(path, next);
            Check.That(File.ReadAllText(path) == first + "\n" + next + "\n", "clean append adds exactly one line");
            foreach (string tail in new[] { "{\"offsets\":[", """{"offsets":[-15]}""", "\0\0" })
            {
                File.WriteAllText(path, first + "\n" + tail, new UTF8Encoding(false));
                DurableIO.AppendLine(path, next);
                var last = Journal.ReadLastEntry(path);
                Check.That(last is { Offsets: [-10], Reason: Journal.ManualTakeover }, "manual takeover after unterminated tail");
            }
            DurableIO.AppendLine(path, JsonSerializer.Serialize(new AppliedEntry { Reason = Journal.UnreadBaseline }));
            Check.That(Journal.ReadLastEntry(path) == null, "unread manual baseline cannot reuse a previous test's CO");
            DurableIO.AppendLine(path, next);
            Check.That(Journal.ReadLastEntry(path)?.Reason == Journal.ManualTakeover, "later manual takeover supersedes missing baseline");
            File.WriteAllText(path, "{\"ppt\":130}\n{\"ppt\":");
            DurableIO.AppendLine(path, """{"ppt":165}""");
            Check.That(NdjsonJournal.ReadLast<PboSnapshot>(path, _ => true)?.Ppt == 165, "PBO after torn write");
            File.WriteAllText(path, "{\"margins\":[0]}\n{\"margins\":[");
            DurableIO.AppendLine(path, """{"margins":[-3]}""");
            Check.That(NdjsonJournal.ReadLast<CsSnapshot>(path, _ => true)?.Margins is [-3], "CS after torn write");
        }
        finally { File.Delete(path); }
    }
}
