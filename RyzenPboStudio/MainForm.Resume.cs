using System.Runtime.InteropServices;

namespace RyzenPboStudio;

// UI thread only. A manual CO/CS change may be made during stress, but BIOS writes and new tests are exclusive.
internal readonly record struct WorkState(bool Testing = false, bool Measuring = false, bool BiosWriting = false, bool Applying = false)
{
    public bool Running => Testing || Measuring;
    public bool CanStart => !Running && !BiosWriting && !Applying;
}

/// <summary>Sleep and hibernation: the CPU loses power and can come back with the BIOS values. A running test is stopped,
/// since it would go on without the CO under test; otherwise boot-apply writes the saved values again.</summary>
internal sealed partial class MainForm
{
    private const int ResumeSettleMs = 5000;
    private const int SuspendReadMs = 1500;   // Windows gives a program about 2 s before it suspends

    private sealed record SmuState(List<int?> Co, List<int>? Cs, PboSnapshot Pbo);

    private SmuState? _beforeSleep;           // null when it could not be read in time
    private bool _stoppedBySleep, _resumed, _resumeBusy;

    private WorkState Work => new(_testActive, _measureTask is { IsCompleted: false },
        (_memOcPage?.IsWriting ?? false) || _pboBiosWriting, _bootApplying || _coApplying || _csApplying || _pboApplying || _installingUpdate);
    private bool TaskRunning => Work.Running;

    private bool CanWriteBios()
    {
        if (Work.CanStart) return true;
        ThemedDialog.Show(this, TaskRunning ? L.T("Cannot write to BIOS while a test or measurement is running.")
            : L.T("Settings are being written; wait for it to finish"), L.T("Write to BIOS"));
        return false;
    }

    private void OnPowerBroadcast(int powerEvent)
    {
        const int PBT_APMSUSPEND = 0x0004, PBT_APMRESUMEAUTOMATIC = 0x0012;
        if (powerEvent is not (PBT_APMSUSPEND or PBT_APMRESUMEAUTOMATIC)) return;
        if (TaskRunning)
        {
            _stoppedBySleep = true;
            StopTest(this, EventArgs.Empty);
        }
        if (powerEvent == PBT_APMRESUMEAUTOMATIC)
        {
            _ = AfterResumeAsync();
            return;
        }
        _beforeSleep = null;
        if (!Work.CanStart || !_editorsReady || !AutoStart.BootApplyEnabled) return;
        var read = Task.Run(ReadSmuState);
        try { if (read.Wait(SuspendReadMs)) _beforeSleep = read.Result; }
        catch (AggregateException) { }
    }

    private SmuState ReadSmuState() => new(
        RyzenSmu.TryReadOffsets(RyzenSmu.SlotCount),
        RyzenSmu.IsCurveShaperSupported() ? ReadCsSnapshot().Margins : null,
        ReadPboSnapshot());

    private async Task AfterResumeAsync()
    {
        _resumed = true;
        if (_resumeBusy) return;   // slept again meanwhile: the loop below runs once more
        _resumeBusy = true;
        try
        {
            while (_resumed && !IsDisposed)
            {
                _resumed = false;
                if (_stoppedBySleep) await ReportSleepStopAsync();
                else if (AutoStart.BootApplyEnabled) await ReapplyAfterResumeAsync();
            }
        }
        catch (Exception e)
        {
            Log.Write(L.F("{0} error: {1}", L.T("After resume"), e.Message), "ERROR");
        }
        finally
        {
            _resumeBusy = false;
        }
    }

    private async Task ReportSleepStopAsync()
    {
        while (TaskRunning && !IsDisposed) await Task.Delay(300);
        _stoppedBySleep = false;
        if (IsDisposed) return;
        string text = L.T("The system went to sleep, so the test was stopped. CO, CS and PBO may be back at the BIOS values; apply them again before testing.");
        Log.Write(text, "WARN");
        SetStatus(L.T("Test stopped by system sleep"), Theme.Warn);
        // A dialog would block an AI client, and nobody sees one while the window is in the tray.
        if (!AppSettings.Current.ExpertMode && Visible && _aiClients == 0)
            ThemedDialog.Show(this, text, L.T("Test stopped by system sleep"));
    }

    /// <summary>Writes the saved CO / CS and the last applied PBO limits again where the CPU no longer runs what it ran
    /// before sleep. Values that survived stay, even when they differ from the saved ones.</summary>
    private async Task ReapplyAfterResumeAsync()
    {
        while (!_editorsReady || !_bootSequenceDone || _bootApplying || _coApplying || _csApplying || _pboApplying || (_memOcPage?.IsWriting ?? false) || _pboBiosWriting)
        {
            await Task.Delay(300);
            if (IsDisposed) return;
        }
        // An interrupted test restores the values itself when it continues.
        if (TaskRunning || _installingUpdate || Workspace.WasInterrupted()) return;

        _bootApplying = true;
        SetControlsEnabled(false);
        SetStatus(L.T("Applying after resume..."), Theme.Warn);
        try
        {
            await Task.Delay(ResumeSettleMs);
            if (IsDisposed || _resumed) return;   // slept again: start over

            var profile = CoProfile.Load();
            if (profile.Offsets.Count == 0 || profile.Offsets.Count != RyzenSmu.SlotCount)
            {
                Log.Write(L.T("After resume: no saved CO profile that matches this CPU, nothing written"), "WARN");
                ResumeFailed();
                return;
            }

            var before = _beforeSleep;
            _beforeSleep = null;
            var csState = _csState;
            var (ok, written) = await Task.Run(() => WriteAfterResume(profile.Offsets, csState, before));
            if (IsDisposed) return;
            if (written.Count > 0)
            {
                await OnCoRefresh();
                if (written.Contains("CS") && !IsDisposed) await OnCsRefresh();
                if (IsDisposed) return;
            }
            if (!ok) ResumeFailed();
            else SetStatus(written.Count > 0 ? L.F("Applied {0} after resume", string.Join("/", written)) : L.T("Ready"), Theme.Success);
        }
        finally
        {
            _bootApplying = false;
            if (!IsDisposed) SetControlsEnabled(true);
        }
    }

    private void ResumeFailed()
    {
        string text = L.T("Apply after resume failed, see the log");
        SetStatus(text, Theme.Danger);
        if (!Visible) _tray?.ShowBalloonTip(8000, "AMD Ryzen PBO Studio", text, ToolTipIcon.Warning);
    }

    private (bool ok, List<string> written) WriteAfterResume(List<int> savedCo, CsState csState, SmuState? before)
    {
        var written = new List<string>();
        RyzenSmu.RelocatePowerTable();   // hibernation runs the BIOS again, which may place the table elsewhere
        var now = ReadSmuState();
        var savedPbo = PboJournal.ReadLastSaved();

        bool co = (before == null || !now.Co.SequenceEqual(before.Co))
                  && Enumerable.Range(0, savedCo.Count).Any(i => !RyzenSmu.IsSlotDisabled(i) && now.Co[i] != savedCo[i]);
        // Old BIOS cannot read CS back, so it is written whenever a match cannot be confirmed.
        bool cs = RyzenSmu.IsCurveShaperSupported() && csState.HasMargins
                  && (now.Cs == null || !(before?.Cs is { } b && now.Cs.SequenceEqual(b)) && !now.Cs.SequenceEqual(csState.Margins));
        bool pbo = savedPbo != null && !(before != null && SamePbo(now.Pbo, before.Pbo)) && !SamePbo(now.Pbo, savedPbo);
        if (!co && !cs && !pbo)
        {
            Log.Write(L.T("After resume: CO/CS and PBO values unchanged, not written"));
            return (true, written);
        }
        if (!AutoStart.MarkBootApplyPending())
        {
            Log.Write(L.T("Cannot write the startup apply guard flag; to be safe, CO/CS and PBO values were not applied"), "WARN");
            return (false, written);
        }

        bool ok = true;
        var cppcBefore = pbo ? CppcLimit.Snapshot() : null;   // an Fmax / PPT write can replace MaxPerf
        if (co)
        {
            bool done = Tuning.Apply(savedCo, "BOOT", null, "resume-apply");
            Log.WriteCo(done ? L.T("After resume, CO applied:") : L.T("After resume, CO write failed:"), savedCo, level: done ? "INFO" : "ERROR");
            ok &= done;
            written.Add("CO");
        }
        if (cs)
        {
            bool done = RyzenSmu.SetCurveShaper(csState.ToGrid());
            Log.Write(done ? L.T("After resume: Curve Shaper applied") : L.T("After resume: Curve Shaper write failed, see above"), done ? "INFO" : "ERROR");
            ok &= done;
            written.Add("CS");
        }
        if (pbo)
        {
            ok &= RestorePbo(savedPbo!, L.T("After resume"), out _);
            if (cppcBefore != null) ok &= CppcLimit.RestoreSnapshot(cppcBefore, L.T("After resume"));
            written.Add("PBO");
        }
        return (ok, written);
    }

    /// <summary>Whether the values known on both sides match; false when none are. PM Table limits are rounded floats, so
    /// a 1 W / 1 A difference is reading noise.</summary>
    private static bool SamePbo(PboSnapshot a, PboSnapshot b)
    {
        bool?[] same =
        [
            a.Fmax is { } fa && b.Fmax is { } fb ? fa == fb : null,
            Near(a.Ppt, b.Ppt), Near(a.Edc, b.Edc), Near(a.Tdc, b.Tdc),
        ];
        return same.Any(s => s == true) && same.All(s => s != false);

        static bool? Near(int? x, int? y) => x is { } p && y is { } q ? Math.Abs(p - q) <= 1 : null;
    }
}

/// <summary>Keeps Windows from sleeping by itself. The request belongs to the calling thread: end it on the same one.</summary>
internal static class KeepAwake
{
    private const uint ES_CONTINUOUS = 0x80000000, ES_SYSTEM_REQUIRED = 0x00000001;

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    public static void Begin() => SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED);

    public static void End() => SetThreadExecutionState(ES_CONTINUOUS);
}
