using RyzenPboStudio.CurveShaper;

internal static partial class Checks
{
    private static void CoverageClearing()
    {
        var dir = Directory.CreateTempSubdirectory("Ryzen-coverage-clear-");
        string PathFor(Guid id) => Path.Combine(dir.FullName, $"{id:N}.json");
        int sequence = 0;
        CoverageRun Record(CoverageStore data, string cpu, bool stop = true)
        {
            var time = CoverageStart.AddMinutes(++sequence);
            data.StartManual(cpu, "OCCT", time);
            var run = data.Current!;
            data.Observe(cpu, new Sensors(time.AddSeconds(1), false, 100,
                [new Reading(0, 0, 5100, null, null, 70, "CCD", Load: 100)]));
            if (stop) data.Stop(end: time.AddSeconds(2));
            return run;
        }
        try
        {
            using var store = new CoverageStore(dir.FullName);
            string unrelated = Path.Combine(dir.FullName, "settings.json");
            string corrupt = PathFor(Guid.NewGuid());
            File.WriteAllText(unrelated, "{}");
            File.WriteAllText(corrupt, "{");
            var first = Record(store, TestCpu);
            var second = Record(store, TestCpu);
            var ids = new HashSet<Guid> { first.Id, second.Id };
            var later = Record(store, TestCpu, false);
            Test(store.ClearHistory(ids) == 0 && store.Runs.Count == 3, "recording blocks deletion");
            using (var other = new CoverageStore(dir.FullName))
            {
                Test(other.Runs.Count == 3 && other.ClearHistory(new HashSet<Guid> { later.Id }) == 0 &&
                    File.Exists(PathFor(later.Id)), "another instance cannot clear an active external capture");
            }
            store.Stop(end: later.Started.AddSeconds(2));
            int revision = store.Revision;
            using (File.Open(PathFor(second.Id), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Test(store.ClearHistory(ids) == 1 && store.Revision > revision &&
                    !File.Exists(PathFor(first.Id)) && store.Runs.Any(r => r.Id == second.Id) && store.Runs.Any(r => r.Id == later.Id),
                    "locked histories and runs created after confirmation stay visible");
            }
            Test(store.ClearHistory(ids) == 1 && store.ClearHistory(ids) == 0, "retry only remaining record");
            store.Reload();
            Test(store.Runs.Single().Id == later.Id && store.Skipped == 1, "clear survives reload, excludes later capture");
            Record(store, "另一处理器");
            using (var chart = new CoverageForm(store, () => (TestCpu, "实时采样"))
                { StartPosition = FormStartPosition.Manual, Location = new Point(-15000, 0), ShowInTaskbar = false })
            {
                chart.Show();
                var clear = chart.Controls.OfType<Button>().Single(b => b.Text == "清空历史");
                var export = chart.Controls.OfType<Button>().Single(b => b.Text == "导出 CSV");
                void ClickClear(bool confirm, bool all = false)
                {
                    bool visited = false, safeDefault = false, target = false;
                    chart.BeginInvoke(new Action(() =>
                    {
                        var dialog = Application.OpenForms.OfType<CoverageClearDialog>().Single();
                        visited = true;
                        safeDefault = !dialog.AllCpus && dialog.AcceptButton == dialog.CancelButton &&
                            dialog.ActiveControl?.Text == "取消";
                        dialog.Controls.OfType<CheckBox>().Single().Checked = all;
                        target = dialog.Controls.OfType<Label>().Any(t => t.Text == (all ? "全部处理器" : TestCpu))
                            && dialog.Controls.OfType<Label>().Any(t => t.Text.Contains(all ? "2 条" : "1 条"));
                        dialog.Controls.OfType<Button>().Single(b => b.Text == (confirm ? "确认清空" : "取消")).PerformClick();
                    }));
                    clear.PerformClick();
                    Test(visited && safeDefault && target, "confirm dialog defaults to cancel and shows the exact scope");
                }
                ClickClear(false);
                Test(store.Runs.Count == 2 && clear.Enabled && export.Enabled, "cancel retains history and filtering");
                ClickClear(true);
                Test(store.Runs.Single().Cpu == "另一处理器" && !clear.Enabled && !export.Enabled,
                    "clear selected processor only and immediately reset chart");
                Record(store, TestCpu);
                chart.Controls.OfType<Button>().Single(b => b.Text == "显示次数").PerformClick();
                ClickClear(true, true);
                Test(store.Runs.Count == 0 && !clear.Enabled && !export.Enabled, "all processors require explicit choice");
                chart.Close();
            }
            using (var reopened = new CoverageStore(dir.FullName))
            {
                Test(reopened.Runs.Count == 0 && File.ReadAllText(unrelated) == "{}" && File.ReadAllText(corrupt) == "{",
                    "reopening keeps history empty and leaves unrelated and malformed files untouched");
                Record(reopened, TestCpu);
                reopened.Reload();
                Test(reopened.Runs.Count == 1, "new recording after clear");
            }

            var blocked = Path.Combine(dir.FullName, "blocked");
            File.WriteAllText(blocked, "x");
            using (var retry = new CoverageStore(blocked))
            {
                var unsaved = Record(retry, TestCpu);
                Test(retry.Error != null && retry.Runs.Count == 1, "fixture has a pending failed write");
                File.Delete(blocked);
                Directory.CreateDirectory(blocked);
                Test(retry.ClearHistory(new HashSet<Guid> { unsaved.Id }) == 1 && retry.Error == null,
                    "clear cancels pending write");
            }
            Test(!Directory.EnumerateFiles(blocked).Any(), "dispose does not resurrect cleared records");
        }
        finally { dir.Delete(recursive: true); }
    }
}
