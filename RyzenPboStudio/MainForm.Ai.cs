using System.Text.Json;

namespace RyzenPboStudio;

/// <summary>MCP control: runs the requests of the pipe clients while the user has it switched on in Settings.</summary>
internal sealed partial class MainForm : IAiHost
{
    private volatile bool _aiEnabled;            // Not saved: every start begins with MCP control off.
    private volatile PboValues? _aiPboCeiling;   // Highest PBO values AI may write, set when the user switches MCP control on.
    private AiPipeServer? _aiServer;
    private int _aiClients;
    private readonly AiLogBuffer _aiLog = new();
    private readonly List<object> _aiReports = new();   // Latest TestReport / MeasureReport objects; UI thread only.
    private MultiTestSettings? _aiPlan;                 // Plan of the running AI test, also used when it is restarted.
    private object? _aiHandedOver;                      // Interrupted test the user handed over to AI, until the next test starts.
    private Action? _aiRestoreSelection;                // Puts the user's test choices back after an AI test.
    private string? _aiCpuName;
    private bool? _aiLaptop;
    private int? _aiStockFmax;   // 0 when this CPU offers no reading.

    public bool AiEnabled => _aiEnabled;
    public string AiAppVersion => HeaderBar.DisplayVersion;

    /// <summary>Switches MCP control; switching it on asks first.</summary>
    private async Task SetAiEnabledAsync(Form owner, bool on)
    {
        if (on)
        {
            var ceiling = await Task.Run(() => AiGuard.PboCeiling(ReadPboValues(), SystemInfo.IsLaptop(), CoreTopology.CcdCount));
            if (owner.IsDisposed) return;
            string limits = DescribePbo(ToSnapshot(ceiling)) + (ceiling.Scalar is { } s ? $" / Scalar {s}X" : "");
            if (!ThemedDialog.Ask(owner,
                    L.F("While this is on, AI can do the following without asking each time:\n\n" +
                        "• Start and stop tests, including yours\n• Write CO and Curve Shaper, lowered by at most {0} per write\n" +
                        "• Run Voltage Alignment, which lowers CO step by step on its own, possibly much further\n• Write PBO up to {1}, and limit CCD frequency\n" +
                        "• Save and load profiles, and switch the startup apply\n• Fill in memory targets; only you can write them to the BIOS\n\n" +
                        "It switches off when the program closes.", AiGuard.MaxDecrease, limits),
                    L.T("MCP control"), L.T("Turn on"), L.T("Cancel"),
                    L.T("Unstable values can crash or restart the PC. Save your work first.")))
                return;
            _aiPboCeiling = ceiling;
        }
        _aiEnabled = on;
        Log.Write(on ? L.T("MCP control on") : L.T("MCP control off"));
        SyncAiServer();
    }

    private void SyncAiServer()
    {
        if (!_aiEnabled)
        {
            _aiServer?.Dispose();
            _aiServer = null;
        }
        else if (_aiServer == null)
        {
            _aiServer = new AiPipeServer(this);
            _aiServer.Start();
        }
        RefreshAiBadge();
    }

    private void RefreshAiBadge() => _headerBar.SetBadge(
        !_aiEnabled ? null : _aiClients > 0 ? L.T("MCP connected") : L.T("MCP not connected"),
        _aiClients > 0 ? Theme.Success : Theme.TextLo);

    public void OnAiClientsChanged(int count, string client, bool connected)
    {
        Log.Write(connected ? L.F("AI connected: {0}", client) : L.F("AI disconnected: {0}", client));
        Ui(() =>
        {
            _aiClients = count;
            RefreshAiBadge();
        });
    }

    public void OnAiError(string message) => Log.Write(L.F("{0} error: {1}", "AI", message), "ERROR");

    // Requests

    public Task<object> RunAiMethodAsync(string method, JsonElement? args) => method switch
    {
        "get_status" => OnUi(AiStatusAsync),
        "get_monitor" => Task.FromResult(AiMonitor()),
        "get_tuning" => Task.Run(AiTuning),
        "get_log" => Task.FromResult(AiLog(AiProtocol.Parse<LogParams>(args))),
        "get_test_result" => OnUi(() => Task.FromResult(AiResult(AiProtocol.Parse<ResultParams>(args).Id))),
        "get_memory" => OnUi(AiMemoryAsync),
        "list_memory_presets" => Task.Run(AiMemoryPresets),
        "fill_memory" => OnUi(() => AiFillMemoryAsync(AiProtocol.Parse<MemFillParams>(args))),
        "start_test" => OnUi(() => AiStartTestAsync(AiProtocol.Parse<TestParams>(args))),
        "stop_test" => OnUi(() => Task.FromResult(AiStop())),
        "start_measure" => OnUi(() => Task.FromResult(AiStartMeasure())),
        "start_htfmax" => OnUi(() => Task.FromResult(AiStartHtfmax())),
        "apply_co" => OnUi(() => AiApplyCoAsync(AiProtocol.Parse<CoParams>(args))),
        "apply_pbo" => OnUi(() => AiApplyPboAsync(AiProtocol.Parse<PboValues>(args))),
        "apply_cs" => OnUi(() => AiApplyCsAsync(AiProtocol.Parse<CsParams>(args))),
        "start_align" => OnUi(() => AiStartAlignAsync(AiProtocol.Parse<AlignParams>(args))),
        "limit_ccd" => OnUi(() => AiLimitCcdAsync(AiProtocol.Parse<LimitParams>(args))),
        "save_profile" => OnUi(() => AiSaveProfileAsync(AiProtocol.Parse<ProfileParams>(args))),
        "load_profile" => OnUi(() => AiLoadProfileAsync(AiProtocol.Parse<ProfileParams>(args))),
        "set_startup" => OnUi(() => AiSetStartupAsync(AiProtocol.Parse<StartupParams>(args))),
        "set_options" => OnUi(() => Task.FromResult(AiSetOptions(AiProtocol.Parse<OptionParams>(args)))),
        "export" => OnUi(() => AiExportAsync(AiProtocol.Parse<ExportParams>(args))),
        _ => throw new AiException("unknown_method", method),
    };

    /// <summary>Runs a request on the UI thread, which owns the run state and every editor.</summary>
    private Task<object> OnUi(Func<Task<object>> work)
    {
        var result = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!IsHandleCreated || IsDisposed) throw new AiException("busy", "The program is starting or closing.");
        BeginInvoke(async () =>
        {
            try { result.SetResult(await work()); }
            catch (Exception e) { result.SetException(e); }
        });
        return result.Task;
    }

    /// <summary>What keeps AI from starting a test, a measurement or a write; null when nothing does.</summary>
    private string? AiBlocker() =>
        _testActive ? "a stress test is running"
        : _measureTask is { IsCompleted: false } ? "a single-core measurement is running"
        : UpdateBlocked(notify: false) ? "settings are being written to the BIOS"
        : _coApplying || _pboApplying || _csApplying ? "settings are being written"
        : !_editorsReady || _bootApplying || !_bootSequenceDone ? "the program is still starting"
        : _installingUpdate ? "an update is being installed"
        : Application.OpenForms.Cast<Form>().Any(f => f.Modal) ? "a dialog is open in the program and waits for the user"
        : null;

    /// <summary>The switch is checked again here: it can change between the pipe thread and the UI thread.</summary>
    private void RequireReady()
    {
        AiPipeServer.RequireEnabled(_aiEnabled);
        if (AiBlocker() is { } why) throw new AiException("busy", $"Not started: {why}.");
        if (Workspace.WasInterrupted())
            throw new AiException("interrupted_test", "A test was cut off by a crash or restart. The user must continue it with Start, or drop it by " +
                                  "closing the program, before AI can test or write.");
    }

    private async Task<object> AiStatusAsync()
    {
        _aiCpuName ??= await Task.Run(() => SystemInfo.GetCpuName() ?? "");
        _aiLaptop ??= await Task.Run(SystemInfo.IsLaptop);
        _aiStockFmax ??= await Task.Run(() => RyzenSmu.TryReadBoostBaseline(out int mhz) ? mhz : 0);
        var disabled = await Task.Run(DisabledSlots);
        var cppc = _monitorView?.CppcPerf ?? [];
        bool interrupted = !_testActive && Workspace.WasInterrupted();
        var test = _testReport?.Snapshot();
        return new
        {
            app_version = AiAppVersion,
            blocked_by = AiBlocker(),
            cpu = new
            {
                name = _aiCpuName,
                laptop = _aiLaptop,
                stock_fmax_mhz = _aiStockFmax > 0 ? _aiStockFmax : null,
                ccds = CoreTopology.CcdCount,
                cores = disabled.Select((off, i) => new
                {
                    core = i, ccd = i / CppcLimit.CoresPerCcd, enabled = !off,
                    cppc = i < cppc.Length && cppc[i] > 0 ? cppc[i] : (uint?)null,
                }).ToList(),
            },
            running = _testActive && test != null
                ? new { id = test.Id, kind = "test", source = test.Source, test = test.CurrentTest, round = test.Round, rounds = test.Rounds }
                : _measureTask is { IsCompleted: false }
                    ? new { id = _measureReport!.Id, kind = _measureReport.Kind,
                            source = _measureReport.Source, test = (string?)null, round = 0, rounds = 0 }
                    : null,
            last_id = _aiReports.Count > 0 ? ReportIdOf(_aiReports[^1]) : null,
            interrupted_test = interrupted ? InterruptedTestInfo() : null,
            handed_over_test = _aiHandedOver,
            last_co_write = Journal.ReadLastEntry() is { } e ? new { time = e.Ts, reason = e.Reason, co = e.Offsets } : null,
            co_backoff_step = Config.StepOnError,
            startup = new { apply_pbo = _bootApplyOn, limit_ccds = AutoStart.LimitApplyEnabled },
            options = AiOptions(),
        };
    }

    private static object InterruptedTestInfo()
    {
        var state = Workspace.LoadState();
        return new { mode = state?.TestMode, step = state?.SeqPhase, scope = state?.TestScope, co = state?.Offsets };
    }

    /// <summary>Drops the interrupted test and leaves the next step to AI.</summary>
    private void HandOverInterruptedTest()
    {
        _aiHandedOver = InterruptedTestInfo();
        Workspace.ClearState();
        Workspace.ClearInProgress();
        AutoStart.ResetResumeCount();
        Log.Write(L.T("Interrupted test handed over to AI"));
        SetStatus(L.T("Handed over to AI · reconnect the AI client to go on"), Theme.Warn);
    }

    private object AiMonitor()
    {
        if (_monitorView?.Latest is not { } s) throw new AiException("no_data", "No monitor data yet.");
        double age = (DateTime.Now - s.Time).TotalSeconds;
        // The monitor pauses while the window is hidden.
        return new { age_seconds = Math.Round(age, 1), stale = age > 3 + 3 * AppSettings.Current.MonitorIntervalMs / 1000.0, data = s };
    }

    private object AiLog(LogParams p) => _aiLog.Read(p.After, p.Limit);

    private object AiTuning()
    {
        var co = RyzenSmu.TryReadOffsets(_coSlotCount);
        var pbo = ReadPboValues();
        bool csSupported = RyzenSmu.IsCurveShaperSupported(), csReadable = false;
        int[,]? cs = csSupported ? RyzenSmu.ReadCurveShaper(out csReadable) : null;
        return new
        {
            co = co.Select((v, i) => new { core = i, co = v, enabled = !RyzenSmu.IsSlotDisabled(i) }).ToList(),
            pbo,
            curve_shaper = new { supported = csSupported, readable = csReadable, cells = csReadable ? CsCells(cs!) : null },
            ccd_limits = CcdLimits(),
            limits = new
            {
                co_min = VoltageAlign.GenerationCoMin(),
                co_max = Config.CoMax,
                cs_min = AiGuard.CsMin,
                cs_max = AiGuard.CsMax,
                max_decrease_per_write = AiGuard.MaxDecrease,
                pbo_ceiling = _aiPboCeiling,
                fmax_min = FmaxMin(),
                fmax_step = AiGuard.FmaxStep,
            },
        };
    }

    /// <summary>Frequency limit of each CCD; null when this CPU or BIOS offers none.</summary>
    private object? CcdLimits()
    {
        if (!CppcLimit.IsSupported) return null;
        return Enumerable.Range(0, CoreTopology.CcdCount).Select(ccd =>
        {
            bool limited = CppcLimit.IsLimited(ccd);
            int? user = limited ? CppcLimit.UserTarget(ccd) : null, ai = limited && user == null ? CppcLimit.AiTarget(ccd) : null;
            var cores = ai != null ? CppcLimit.AiCoreMHz(ccd)?.OrderBy(c => c.Key).Select(c => new { core = c.Key, mhz = c.Value }).ToList() : null;
            return new { ccd, limited, set_by = user != null ? "user" : ai != null ? "ai" : limited ? "system" : null, mhz = user ?? ai, cores };
        }).ToList();
    }

    private object AiResult(string? id)
    {
        object report = (id == null ? _aiReports.LastOrDefault() : _aiReports.FirstOrDefault(r => ReportIdOf(r) == id))
            ?? throw new AiException("not_found", id == null ? "No test or measurement has run since the program started."
                                                             : $"No result with id \"{id}\"; only the latest {MaxAiReports} since the program started are kept.");
        if (report is TestReport t) return new { kind = "test", test = t.Snapshot() };
        var m = (MeasureReport)report;
        var (outcome, finished, rows, co) = m.Snapshot();
        return new
        {
            kind = m.Kind,
            measurement = new
            {
                id = m.Id, source = m.Source, outcome, started_at = m.StartedAt, finished_at = finished, co, htfmax = m.Htf,
                cores = rows.Select(r =>
                {
                    var align = m.Align?.Judge(r, rows);
                    return new
                    {
                        core = r.Slot, ccd = r.Ccd, freq_mhz = Math.Round(r.Freq), eff_freq_mhz = Math.Round(r.EffFreq),
                        vid = Math.Round(r.Vid, 3), tel = Math.Round(r.Tel, 3), core_vid = r.CoreVid > 0 ? Math.Round(r.CoreVid, 3) : (double?)null,
                        temp_c = Math.Round(r.Temp, 1), power_w = Math.Round(r.Power, 1), errors = r.Errors, valid = r.Valid,
                        align_state = align?.State, align_delta_mv = align?.DeltaMv,
                    };
                }).ToList(),
            },
        };
    }

    // Tests

    private const int MaxAiReports = 10;

    private void RememberReport(object report)
    {
        _aiReports.Add(report);
        if (_aiReports.Count > MaxAiReports) _aiReports.RemoveAt(0);
    }

    private static string ReportIdOf(object report) => report is TestReport t ? t.Id : ((MeasureReport)report).Id;

    private bool AiTestRunning => _testReport is { Source: "ai" };

    private async Task<object> AiStartTestAsync(TestParams p)
    {
        RequireReady();
        var disabled = await Task.Run(DisabledSlots);
        RequireReady();   // The state can change during the read.
        var plan = AiGuard.PlanTest(p, MultiTestNames, YCruncher.BenchMode, disabled, CoreTopology.CcdCount, Config.DefaultDuration, Config.DefaultBkt);
        try { YCruncher.FindExe(); }
        catch (FileNotFoundException) { throw new AiException("y_cruncher_missing", "y-cruncher is not in tools\\y-cruncher next to the program."); }

        var multi = _multi.Clone();
        if (plan.Steps != null) multi.Sequence = plan.Steps.Select(s => new SeqStep { Test = s.Test, Rounds = s.Rounds, Seconds = s.Seconds }).ToList();
        if (plan.ComboTests != null) multi.ComboTests = plan.ComboTests;
        multi.ComboRounds = plan.ComboRounds ?? multi.ComboRounds;
        multi.ComboSeconds = plan.ComboSeconds ?? multi.ComboSeconds;

        // The page shows what runs; the user's own choices return when the test ends.
        var (combo, mode, seconds, rounds) = (_modeCombo.SelectedIndex, _selectedMode, _durationBox.Text, _roundsBox.Text);
        var (scope, ccd, cores, auto) = (_testScope, _scopeCcd, _customCores, _autoAdjust);
        _aiRestoreSelection = () =>
        {
            _modeCombo.SelectedIndex = combo;
            SelectMode(mode);
            (_durationBox.Text, _roundsBox.Text) = (seconds, rounds);
            (_testScope, _scopeCcd, _customCores, _autoAdjust) = (scope, ccd, cores, auto);
            RestyleScopeButtons();
            RestyleAdjustButtons();
        };
        _aiPlan = multi;
        SelectMode(plan.Mode);
        (_testScope, _scopeCcd, _customCores, _autoAdjust) = (plan.Scope, plan.Ccd, plan.Cores, plan.AutoAdjust);
        RestyleScopeButtons();
        RestyleAdjustButtons();

        AutoStart.ResetResumeCount();
        Log.Write(L.F("AI started a test: {0} · {1}", plan.Mode, ScopeLabel(plan.Scope, plan.Ccd)));
        BeginTest(plan.Seconds, plan.Rounds, multi.Clone(), "ai");
        ApplySettingsToUi();
        return new { id = _testReport!.Id };
    }

    /// <summary>Called when a test has ended for good, not when it restarts.</summary>
    private void EndAiTest()
    {
        _aiRestoreSelection?.Invoke();
        _aiRestoreSelection = null;
        _aiPlan = null;
    }

    private object AiStartMeasure()
    {
        RequireReady();
        if (!SingleCoreBoost.IsSupported) throw new AiException("unsupported", "The CPU does not support AVX2 / FMA.");
        Log.Write(L.T("AI started Single Core Boost"));
        if (!StartSingleCoreBoost("ai")) throw new AiException("busy", "The measurement could not start.");
        return new { id = _measureReport!.Id, estimated_seconds = _coSlotCount * SingleCoreBoost.SecondsPerCore };
    }

    /// <summary>The HTFmax test window's load ramp without the window.</summary>
    private object AiStartHtfmax()
    {
        RequireReady();
        if (!SyntheticLoad.IsSupported) throw new AiException("unsupported", "The CPU does not support AVX2 / FMA.");
        if (_monitorView is not { } monitor) throw new AiException("no_data", "The monitor is not available.");
        var report = new MeasureReport("ai", "htfmax");
        Log.Write(L.T("AI started the HTFmax test"));
        if (!StartMeasure(L.T("HTFmax Test"), (win, ct) =>
            {
                win.SetTable(["°C", "Freq Limit", "HTFmax"]);
                var result = HtfTestDialog.Run(monitor, ct);
                report.Htf = result;
                foreach (var p in result?.Points ?? []) win.AddRow([p.TempC.ToString(), $"{p.FreqLimitMhz:F0}", p.HtfmaxMhz is { } cap ? $"{cap:F0}" : "--"]);
                return result != null;
            }, report.Finish))
            throw new AiException("busy", "The HTFmax test could not start.");
        _measureReport = report;
        RememberReport(report);
        return new { id = report.Id, max_seconds = HtfTestDialog.MaxSeconds };
    }

    private async Task<object> AiStartAlignAsync(AlignParams p)
    {
        RequireReady();
        int startCo = AiGuard.PlanAlign(p, await Task.Run(VoltageAlign.GenerationCoMin), Config.CoMax);
        RequireReady();
        if (!SingleCoreBoost.IsSupported) throw new AiException("unsupported", "The CPU does not support AVX2 / FMA.");
        Log.Write(L.F("AI started Voltage Alignment, start CO {0}", startCo));
        if (!StartVoltageAlign("ai", startCo)) throw new AiException("busy", "Voltage Alignment could not start.");
        return new { id = _measureReport!.Id, max_seconds = VoltageAlign.MaxSeconds() };
    }

    private object AiStop()
    {
        AiPipeServer.RequireEnabled(_aiEnabled);
        if (!_testActive && _measureTask is not { IsCompleted: false }) throw new AiException("not_running", "No test or measurement is running.");
        string? id = _testActive ? _testReport?.Id : _measureReport?.Id;
        Log.Write(L.T("AI stopped the running task"));
        StopTest(null, EventArgs.Empty);
        return new { id };
    }

    // Writes

    private List<bool> DisabledSlots() => Enumerable.Range(0, _coSlotCount).Select(RyzenSmu.IsSlotDisabled).ToList();

    private static int FmaxMin() => (int)Math.Max(1000, SystemInfo.GetBaseFrequencyMHz());

    /// <summary>PBO values the CPU runs; null where one cannot be read or this CPU cannot write it.</summary>
    private PboValues ReadPboValues()
    {
        var s = ReadPboSnapshot();
        int scalar = _scalarWritable ? (int)Math.Round(RyzenSmu.ReadPboScalar()) : 0;
        return new PboValues((int?)s.FMax, s.Ppt, s.Edc, s.Tdc, scalar >= 1 ? scalar : null);
    }

    private static PboSnapshot ToSnapshot(PboValues v) => new() { FMax = (uint?)v.Fmax, Ppt = v.Ppt, Edc = v.Edc, Tdc = v.Tdc };

    private static List<object> CsCells(int[,] g)
    {
        var cells = new List<object>();
        for (int b = 0; b < 5; b++)
            for (int t = 0; t < 3; t++)
                cells.Add(new { band = AiGuard.Bands[b], temp = AiGuard.Temps[t], value = g[b, t] });
        return cells;
    }

    private async Task<object> AiApplyCoAsync(CoParams p)
    {
        RequireReady();
        _coApplying = true;   // Taken before the first await, so nothing else can start.
        try
        {
            int n = _coSlotCount;
            var (current, disabled, coMin) = await Task.Run(() => (RyzenSmu.TryReadOffsets(n), DisabledSlots(), VoltageAlign.GenerationCoMin()));
            var target = AiGuard.PlanCo(p, current, disabled, coMin, Config.CoMax);
            var before = current.Select(v => v ?? 0).ToList();
            if (target.SequenceEqual(before)) return new { written = false, verified = true, co = current };

            var (ok, secs) = await WriteCoAsync(target, "AI", Journal.AiApply);
            Log.WriteCo(ok ? L.F("AI CO apply ({0:F1} s):", secs) : L.F("AI CO apply failed ({0:F1} s):", secs), target, before, ok ? "INFO" : "ERROR");
            var after = await Task.Run(() => RyzenSmu.TryReadOffsets(n));
            if (!IsDisposed)
            {
                for (int i = 0; ok && i < n; i++) SetCell(i, target[i]);
                SetStatus(ok ? L.T("Curve Optimizer applied") : L.T("CO apply failed"), ok ? Theme.Success : Theme.Danger);
            }
            return new { written = true, verified = ok, co = after };
        }
        finally
        {
            _coApplying = false;
        }
    }

    private async Task<object> AiApplyPboAsync(PboValues p)
    {
        RequireReady();
        _pboApplying = true;
        try
        {
            var ceiling = _aiPboCeiling ?? throw new AiException("not_allowed", "PBO writes have no ceiling; the user must switch MCP control off and on again.");
            var (current, fmaxMin) = await Task.Run(() => (ReadPboValues(), FmaxMin()));
            var plan = AiGuard.PlanPbo(p, current, ceiling, fmaxMin);
            if (plan is { Fmax: null, Ppt: null, Edc: null, Tdc: null, Scalar: null })
                return new { written = false, verified = true, failed = Array.Empty<string>(), pbo = current };

            SetStatus(L.T("Writing PBO limits..."), Theme.Warn);
            var done = await WritePboAsync(new PboWrite((uint?)plan.Fmax, (uint?)plan.Ppt, (uint?)plan.Edc, (uint?)plan.Tdc, (uint?)plan.Scalar), L.T("PBO Apply"));
            var after = await Task.Run(() =>
            {
                Thread.Sleep(300);   // The PM table shows new limits after its next refresh.
                return ReadPboValues();
            });
            // Crash recovery restores the last record, so it holds everything in effect, not only what changed.
            var rec = ToSnapshot(after);
            if (done.FMax == true) rec.FMax = (uint?)plan.Fmax;
            if (done.Ppt == true) rec.Ppt = plan.Ppt;
            if (done.Edc == true) rec.Edc = plan.Edc;
            if (done.Tdc == true) rec.Tdc = plan.Tdc;
            PboJournal.Record(rec, PboJournal.AiApply);

            var failed = new List<string>();
            if (done.FMax == false) failed.Add("fmax");
            if (done.Ppt == false) failed.Add("ppt");
            if (done.Edc == false) failed.Add("edc");
            if (done.Tdc == false) failed.Add("tdc");
            if (done.Scalar == false) failed.Add("scalar");
            if (!done.Cppc) failed.Add("cppc_max_perf_restore");
            string written = DescribePbo(ToSnapshot(plan)) + (plan.Scalar is { } x ? $" / Scalar {x}X" : "");
            Log.Write(L.F("AI PBO apply: {0}", written) + (done.Ok ? "" : L.T(" (some writes failed, see above)")), done.Ok ? "INFO" : "ERROR");
            if (!IsDisposed)
            {
                void Show(NumericUpDown box, bool? ok, int? value)
                {
                    if (ok == true && value is { } v) box.Value = Math.Clamp(v, box.Minimum, box.Maximum);
                }
                Show(_fmaxBox, done.FMax, plan.Fmax);
                Show(_pptBox, done.Ppt, plan.Ppt);
                Show(_edcBox, done.Edc, plan.Edc);
                Show(_tdcBox, done.Tdc, plan.Tdc);
                if (done.Scalar == true)
                {
                    SelectScalar(plan.Scalar!.Value);
                    _scalarDirty = false;
                }
                SetStatus(done.Ok ? L.T("PBO limits applied (FMax/PPT/EDC/TDC/Scalar)") : L.T("PBO limits partly failed"),
                          done.Ok ? Theme.Success : Theme.Danger);
            }
            return new { written = true, verified = done.Ok, failed, pbo = after };
        }
        finally
        {
            _pboApplying = false;
        }
    }

    /// <summary>Limits a CCD or some of its cores; 0 puts back what was in effect before AI's first limit, also after the program restarted.</summary>
    private async Task<object> AiLimitCcdAsync(LimitParams p)
    {
        RequireReady();
        var (ccd, mhz) = AiGuard.PlanLimit(p, CoreTopology.CcdCount);
        var cores = await Task.Run(() => AiGuard.PlanLimitCores(p, CppcLimit.CoresPerCcd, DisabledSlots()));
        var (supported, userMhz) = await Task.Run(() => CppcLimit.IsSupported ? (true, CppcLimit.UserTarget(ccd)) : (false, null));
        RequireReady();
        if (!supported) throw new AiException("unsupported", "This CPU, or CPPC being off in the BIOS, does not allow a CCD frequency limit.");
        if (userMhz is { } u) throw new AiException("limited_by_user", $"The user already limits CCD{ccd} to {u} MHz; only the user can change that.");
        if (mhz == 0 && !CppcLimit.HasAiLimit(ccd)) return new { written = false, verified = true, ccd_limits = await Task.Run(CcdLimits) };

        var report = new MeasureReport("ai", "limit");
        bool ok = false;
        if (!StartMeasure(L.F("CCD{0} Per-Core Limit", ccd), (win, ct) =>
            {
                CppcLimit.GuardPaused = true;   // The guard would write a limit of the startup apply back.
                try
                {
                    if (mhz == 0) return ok = CppcLimit.UndoAiLimit(ccd);
                    if (CppcLimit.BeforeAiLimit(ccd) is not { } before) return false;
                    win.SetTable(["Core", "MaxPerf", "MHz"]);
                    var result = CppcLimit.Calibrate(_monitorView, ccd, mhz, null, ct, before, cores);
                    foreach (var c in result ?? []) win.AddRow([c.Slot.ToString(), c.Perf.ToString(), $"{c.MHz:F0}"]);
                    if (result != null) CppcLimit.SaveAiLimit(ccd, mhz, before, cores != null ? result : null);
                    return ok = result != null;
                }
                finally { CppcLimit.GuardPaused = false; }
            }, report.Finish))
            throw new AiException("busy", "The limit could not be set.");
        _measureReport = report;
        await _measureTask!;
        if (!IsDisposed) _monitorView?.RefreshFreqLimits();
        return new { written = true, verified = ok, ccd_limits = await Task.Run(CcdLimits) };
    }

    /// <summary>Leaves cs_state.json alone: boot-apply writes what is saved there, and saving is a request of its own.</summary>
    private async Task<object> AiApplyCsAsync(CsParams p)
    {
        RequireReady();
        _csApplying = true;
        try
        {
            var (supported, readable, current) = await Task.Run(() =>
            {
                if (!RyzenSmu.IsCurveShaperSupported()) return (false, false, new int[5, 3]);
                var g = RyzenSmu.ReadCurveShaper(out bool r);
                return (true, r, g);
            });
            if (!supported) throw new AiException("unsupported", "This CPU has no Curve Shaper.");
            if (!readable) throw new AiException("read_failed", "This BIOS cannot read Curve Shaper back, so AI writes to it are refused.");
            var target = AiGuard.PlanCs(p, current);
            if (target.Cast<int>().SequenceEqual(current.Cast<int>())) return new { written = false, verified = true, cells = CsCells(current) };

            SetStatus(L.T("Writing Curve Shaper..."), Theme.Warn);
            var (ok, after) = await Task.Run(() =>
            {
                bool sent = RyzenSmu.SetCurveShaper(target);
                var g = RyzenSmu.ReadCurveShaper(out bool r);
                // An all-zero grid may read back as unreadable.
                bool match = g.Cast<int>().SequenceEqual(target.Cast<int>()) && (r || target.Cast<int>().All(v => v == 0));
                return (sent && match, g);
            });
            // Recorded even after a partial write, so crash recovery restores what the CPU runs.
            var state = new CsState();
            state.FromGrid(ok ? target : after);
            CsJournal.Record(new CsSnapshot { Margins = state.Margins }, CsJournal.AiApply);
            string changed = string.Join(L.T(", "), from b in Enumerable.Range(0, 5) from t in Enumerable.Range(0, 3) where target[b, t] != current[b, t]
                                                    select $"{AiGuard.Bands[b].ToUpperInvariant()}/{AiGuard.Temps[t].ToUpperInvariant()} {current[b, t]} → {target[b, t]}");
            Log.Write(L.F("AI Curve Shaper apply: {0}", changed) + (ok ? "" : L.T(" (write error, see above)")), ok ? "INFO" : "ERROR");
            if (!IsDisposed)
            {
                for (int b = 0; ok && b < 5; b++)
                    for (int t = 0; t < 3; t++)
                        _csCells[b, t].Value = target[b, t];
                SetStatus(ok ? L.T("Curve Shaper applied") : L.T("Curve Shaper apply failed"), ok ? Theme.Success : Theme.Danger);
            }
            return new { written = true, verified = ok, cells = CsCells(after) };
        }
        finally
        {
            _csApplying = false;
        }
    }
}
