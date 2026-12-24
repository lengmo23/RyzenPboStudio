namespace RyzenPboStudio;

/// <summary>MCP control of saved profiles, the startup apply and file exports.</summary>
internal sealed partial class MainForm
{
    private static AiException NotSaved(string what) => new("write_failed", $"{what} could not be saved; see get_log.");

    /// <summary>Saves what the CPU runs now, not what the editors show. Nothing is saved unless every requested part is readable.</summary>
    private async Task<object> AiSaveProfileAsync(ProfileParams p)
    {
        var (co, pbo, cs) = AiGuard.PlanProfile(p);
        RequireReady();
        int n = _coSlotCount;
        var (offsets, disabled, limits, grid) = await Task.Run(() =>
        {
            int[,]? g = null;
            if (cs && RyzenSmu.IsCurveShaperSupported())
            {
                g = RyzenSmu.ReadCurveShaper(out bool readable);
                if (!readable) g = null;
            }
            return (co ? RyzenSmu.TryReadOffsets(n) : null, DisabledSlots(), pbo ? ReadPboSnapshot() : null, g);
        });
        RequireReady();
        if (offsets != null && offsets.Where((v, i) => v == null && !disabled[i]).Any())
            throw new AiException("read_failed", "The current CO cannot be read from every core; nothing was saved.");
        if (limits is { FMax: null, Ppt: null, Edc: null, Tdc: null })
            throw new AiException("read_failed", "The current PBO limits cannot be read; nothing was saved.");
        if (cs && grid == null)
            throw new AiException("read_failed", "Curve Shaper is not available or cannot be read back; nothing was saved.");

        if (offsets != null)
        {
            var values = offsets.Select(v => v ?? 0).ToList();
            new CoProfile { Offsets = values }.Save();
            if (!CoProfile.Load().Offsets.SequenceEqual(values)) throw NotSaved("CO");
        }
        if (limits != null)
        {
            PboJournal.Record(limits, PboJournal.AiSave);
            if (PboJournal.ReadLastSaved()?.Ts != limits.Ts) throw NotSaved("PBO");
        }
        if (grid != null)
        {
            _csState.FromGrid(grid);
            _csState.Save();
            if (!CsState.Load().Margins.SequenceEqual(_csState.Margins)) throw NotSaved("Curve Shaper");
        }
        string what = string.Join(" / ", new[] { co ? "CO" : null, pbo ? "PBO" : null, cs ? "CS" : null }.OfType<string>());
        Log.Write(L.F("AI saved the current settings: {0}", what));
        SetStatus(L.F("AI saved the current settings: {0}", what), Theme.Success);
        return SavedProfiles();
    }

    /// <summary>Fills the editors with the saved values, like the Load buttons; the CPU is not written.</summary>
    private Task<object> AiLoadProfileAsync(ProfileParams p)
    {
        var (co, pbo, cs) = AiGuard.PlanProfile(p);
        RequireReady();
        var offsets = CoProfile.Load().Offsets;
        if (co) for (int i = 0; i < _coSlotCount && i < offsets.Count; i++) SetCell(i, offsets[i]);
        if (pbo && PboJournal.ReadLastSaved() is { } limits)
        {
            static void Fill(NumericUpDown box, decimal? value)
            {
                if (value is { } v) box.Value = Math.Clamp(v, box.Minimum, box.Maximum);
            }
            Fill(_fmaxBox, limits.FMax);
            Fill(_pptBox, limits.Ppt);
            Fill(_edcBox, limits.Edc);
            Fill(_tdcBox, limits.Tdc);
        }
        if (cs && CsState.Load() is { HasMargins: true } state)
        {
            var g = state.ToGrid();
            for (int b = 0; b < 5; b++)
                for (int t = 0; t < 3; t++) _csCells[b, t].Value = g[b, t];
        }
        return Task.FromResult(SavedProfiles());
    }

    /// <summary>What the startup apply writes; null for a part that was never saved.</summary>
    private static object SavedProfiles()
    {
        var co = CoProfile.Load().Offsets;
        var pbo = PboJournal.ReadLastSaved();
        var cs = CsState.Load();
        return new
        {
            co = co.Count > 0 ? co : null,
            pbo = pbo == null ? null : new { fmax = pbo.FMax, ppt = pbo.Ppt, edc = pbo.Edc, tdc = pbo.Tdc },
            curve_shaper = cs.HasMargins ? CsCells(cs.ToGrid()) : null,
        };
    }

    /// <summary>The two startup switches. The loop guard of the startup apply works as for the user.</summary>
    private async Task<object> AiSetStartupAsync(StartupParams p)
    {
        if (p is { ApplyPbo: null, LimitCcds: null }) throw new AiException("invalid_params", "Give apply_pbo or limit_ccds.");
        RequireReady();
        if (p.ApplyPbo == true && CoProfile.Load().Offsets.Count != RyzenSmu.SlotCount)
            throw new AiException("not_saved", "There is no saved CO profile for this CPU. Save the tested settings with save_profile first.");
        if (p.LimitCcds is { } limit)
        {
            string? saved = await Task.Run(() =>
            {
                CppcLimit.SetAiStartup(limit);
                return CppcLimit.SavedSummary();
            });
            if (limit && saved == null) throw new AiException("not_saved", "No CCD limit is in effect. Set one with limit_ccd first.");
            if (!AutoStart.SetLimitApply(limit)) throw NotSaved("The startup switch");
            Log.Write(limit ? L.F("Per-Core Limit at startup on: {0}", saved!) : L.T("Per-Core Limit at startup off"));
        }
        if (p.ApplyPbo is { } apply && !SetBootApply(apply)) throw NotSaved("The startup switch");
        if (await Task.Run(AutoStart.Sync) is { } error) throw new AiException("write_failed", error);
        return new
        {
            apply_pbo = _bootApplyOn, limit_ccds = AutoStart.LimitApplyEnabled,
            saved = SavedProfiles(), saved_ccd_limits = await Task.Run(CppcLimit.SavedSummary),
        };
    }

    private static object AiOptions()
    {
        var s = AppSettings.Current;
        return new { confirm_exit = s.ConfirmExit, close_to_tray = s.CloseToTray, hide_at_startup = s.BackgroundStart, check_updates = s.AutoCheckUpdate };
    }

    /// <summary>Changes the auto mode CO step and the plain switches of the settings dialog.</summary>
    private object AiSetOptions(OptionParams p)
    {
        AiGuard.CheckOptions(p, Config.MaxStepOnError);
        RequireReady();
        if (p.CoBackoffStep is { } step && step != Config.StepOnError && !SetBackoffStep(step)) throw NotSaved("The CO step");

        var s = AppSettings.Current;
        var changed = new List<string>();
        bool Set(string label, bool? want, bool now)
        {
            if (want is not { } on || on == now) return now;
            changed.Add($"{label} = {(on ? 1 : 0)}");
            return on;
        }
        s.ConfirmExit = Set(L.T("Confirm before exit"), p.ConfirmExit, s.ConfirmExit);
        s.CloseToTray = Set(L.T("Close to tray"), p.CloseToTray, s.CloseToTray);
        s.BackgroundStart = Set(L.T("Hide the window at startup"), p.HideAtStartup, s.BackgroundStart);
        s.AutoCheckUpdate = Set(L.T("Check for updates at startup"), p.CheckUpdates, s.AutoCheckUpdate);
        if (changed.Count > 0)
        {
            Log.Write($"{L.T("MCP control")}: {string.Join(", ", changed)}");
            // A hidden window needs its tray icon until the user opens it again.
            if (Visible) SyncTray();
            if (!s.Save()) throw NotSaved("The options");
        }
        return new { co_backoff_step = Config.StepOnError, options = AiOptions() };
    }

    /// <summary>Writes the memory targets into the dram folder, or the SPD report into logs; existing files are kept.</summary>
    private async Task<object> AiExportAsync(ExportParams p)
    {
        AiPipeServer.RequireEnabled(_aiEnabled);
        if (p.What is not ("memory" or "spd")) throw new AiException("invalid_params", "what must be memory or spd.");
        string folder = p.What == "memory" ? Workspace.DramDir : Workspace.LogsDir;
        var (name, text) = MemPage.AiExport(p.What);
        string path = Path.Combine(folder, name);
        for (int i = 2; File.Exists(path); i++)
            path = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(name)} ({i}){Path.GetExtension(name)}");
        try
        {
            await Task.Run(() =>
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(path, text, new System.Text.UTF8Encoding(p.What == "spd"));
            });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new AiException("write_failed", e.Message); }
        Log.Write(L.F("AI exported {0}", Path.GetFileName(path)));
        return new { path };
    }
}
