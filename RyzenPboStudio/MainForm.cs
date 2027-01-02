using System.Collections.Concurrent;
using System.Text;

namespace RyzenPboStudio;

internal sealed partial class MainForm : Form, IMessageFilter
{
    // Controls
    private readonly ComboBox _modeCombo = new();
    private PillButton _seqBtn = null!;
    private PillButton _comboBtn = null!;
    private PillButton _autoAdjBtn = null!;
    private PillButton _manualAdjBtn = null!;
    private bool _autoAdjust = true; // Automatic mode backs off CO; manual mode only reports errors.
    private readonly List<PillButton> _scopeBtns = new();
    // Keep detailed test selection and round counts in tooltips to save vertical space.
    private readonly ToolTip _tips = new() { AutoPopDelay = 12000, InitialDelay = 350, ReshowDelay = 120 };
    private readonly TextBox _durationBox = new();
    private readonly TextBox _roundsBox = new();
    private readonly PillButton _startBtn = Primary(L.T("▶  Start"));
    private readonly PillButton _stopBtn = Ghost(L.T("■  Stop"));
    private readonly TextBox _logBox = new(); // Log textbox on the LOGGING page.
    private readonly TextBox _logBoxPbo = new(); // Mirrors log content on the PBO Tuning page.
    private readonly System.Windows.Forms.Timer _logTimer = new() { Interval = 100 };
    private bool _updateBusy; // A check, prompt or install is in progress.
    private bool _updateWaiting; // The user waits for the download, so its progress goes to the status bar.
    private Task<string>? _prepareTask; // Background download and extraction of _prepareVersion.
    private Version? _prepareVersion;
    private Version? _promptedVersion; // Prompted in this session.
    private Version? _knownNewVersion; // Keep a declined update visible on the update button.
    private Version? _forcedVersion; // A forced update being downloaded or waiting for the program to be idle.
    private bool _installingUpdate; // Files are being replaced; the program must not exit.
    private readonly System.Windows.Forms.Timer _forcedUpdateTimer = new() { Interval = 2 * 60 * 60 * 1000 };

    // Align test controls and the combined Start/Stop buttons to one width.
    private const int TestRowWidth = 368;

    // Curve Optimizer editor
    private static string CoUnavailable => L.T("CO readback is unavailable. CO changes are disabled. PBO limits can still be adjusted separately.");
    private const int CoDisplaySlotCount = 16;
    private const int CoSlotsPerColumn = 8;
    private readonly List<NumericUpDown> _coCells = new();
    private int _coSlotCount;
    private readonly PboLimitBox _fmaxBox = new();
    private bool _fmaxWritable = true;

    // PBO limit controls
    private readonly PboLimitBox _pptBox = new();
    private readonly PboLimitBox _edcBox = new();
    private readonly PboLimitBox _tdcBox = new();
    private readonly ComboBox _scalarBox = new();
    private bool _scalarWritable = true;
    private bool _scalarKnown;
    private bool _scalarDirty; // Avoid writing unchanged Scalar, which would enable PBO on Zen3.
    private bool _scalarLoading; // Programmatic Scalar refresh is not a user change.

    // Curve Shaper editor
    private readonly NumericUpDown[,] _csCells = new NumericUpDown[5, 3];
    private PillButton _csApplyBtn = null!;
    private PillButton _csRefreshBtn = null!;
    private PillButton _csLoadBtn = null!;
    private PillButton _csSaveBtn = null!;
    private Label _csTitleLabel = null!;
    private DetachableCard? _coDock, _csDock, _pboDock;
    private volatile CsState _csState = new();

    // Run state
    private readonly ConcurrentQueue<string> _logQueue = new();
    private CancellationTokenSource? _cts;
    private volatile bool _stopRequested;
    private volatile bool _restartRequested; // A manual CO or CS change during the test asked to rerun it from the start.
    private volatile string? _restartReason; // What was changed: "CO" or "Curve Shaper".
    private Task? _testTask;
    private bool _testActive; // From Start until TestFinished has cleaned up; UI thread only.
    private bool _testCompletedNormally;
    private TestReport? _testReport;
    private string _testMode = "VT3";
    private string _selectedMode = "VT3";
    private int _durationSeconds = Config.DefaultDuration;
    private int _singleRounds = Config.DefaultBkt;

    // CCD, EACH, and CUSTOM scopes use a y-cruncher config to restrict logical cores.
    private string _testScope = "ALL";
    private int _scopeCcd;
    private List<int> _customCores = new();

    // VSTv3 is y-cruncher’s alias for VT3.
    private static readonly (string display, string mode, string algo)[] ModeOptions =
    {
        ("BKT — Basecase + Karatsuba (Scalar Integer)", "BKT", "BKT"),
        ("BBP — BBP Digit Extraction (AVX512 Float)", "BBP", "BBP"),
        ("SFTv4 — Small In-Cache FFTv4 (AVX512 Float)", "SFTv4", "SFTv4"),
        ("SNT — Small In-Cache N63 (AVX512 Integer)", "SNT", "SNT"),
        ("SVT — Small In-Cache VT3 (AVX512 Integer)", "SVT", "SVT"),
        ("FFTv4 — Fast Fourier Transform v4 (AVX512 Float)", "FFTv4", "FFTv4"),
        ("N63 — Classic NTT v2 (AVX512 Integer)", "N63", "N63"),
        ("VT3 — Vector Transform v3 (AVX512 Integer)", "VT3", "VSTv3"),
        (L.T("YC018 — Pi Benchmark 5b / 10b (memory-heavy, sized by installed memory)"), YCruncher.BenchMode, "bench"),
    };

    public MainForm(bool autostartLaunch = false, bool eggUnlocked = false, bool inTray = false)
    {
        _autostartLaunch = autostartLaunch;
        Config.StepOnError = _multi.BackoffStep; // Before crash recovery reads it.
        Text = "AMD Ryzen PBO Studio";
        ClientSize = DesignSize;
        FormBorderStyle = FormBorderStyle.None;
        Padding = new Padding(1);
        MaximizeBox = false;
        BackColor = Theme.Bg;
        ForeColor = Theme.TextHi;
        Font = new Font(Theme.FontFamily, 9F);

        if (LoadIcon() is { } icon) Icon = icon;
        BuildUi();
        // An interrupted test asks whether to continue, so that launch always shows the window.
        _startHidden = (inTray || autostartLaunch && AppSettings.Current.BackgroundStart) && !Workspace.WasInterrupted();
        SyncTray();
        FormClosed += (_, _) => DisposeTray();
        InitLimitGuard();
        FormClosed += (_, _) => { _coDock?.CloseWindow(); _csDock?.CloseWindow(); _pboDock?.CloseWindow(); };
        Application.AddMessageFilter(this);
        FormClosed += (_, _) => Application.RemoveMessageFilter(this);
        SetStatus(L.T("Ready"), Theme.Success);
        Shown += async (_, _) => await RunStartupOnceAsync();
        Load += (_, _) => FitToScreen();

        Log.OnLine += line => _logQueue.Enqueue(line);
        Log.OnLine += _aiLog.Add;
        FormClosed += (_, _) => _aiServer?.Dispose();
        FormClosed += (_, _) => _coverage.Dispose();
        _logTimer.Tick += OnLogTimer;
        _logTimer.Start();

        Log.Write(L.T("Program started"));
        ProcessorIdle.RecoverIfPending();
        if (eggUnlocked) Log.Write(L.T("Congratulations! Easter egg unlocked!"));
        if (Workspace.WasInterrupted())
        {
            var st = Workspace.LoadState();
            string resumeHint = st != null && st.TestMode == "SEQ" && !string.IsNullOrEmpty(st.SeqPhase)
                ? L.F(" · continues from the interrupted {0} stage", st.SeqPhase)
                : "";
            // A manual CO change after interruption takes ownership of the offsets; resume the stage without backoff.
            if (Journal.ReadLastEntry()?.Reason == Journal.ManualTakeover)
            {
                SetStatus(L.F("Last test was interrupted · CO taken over manually, Start continues with it{0}", resumeHint), Theme.Warn);
                Log.Write(L.F("Last test was interrupted; CO was taken over manually and will not be adjusted automatically{0}", resumeHint), "WARN");
            }
            else
            {
                SetStatus(L.F("Last test was interrupted · Start backs off and restores CO{0}", resumeHint), Theme.Warn);
                Log.Write(L.F("Last test was interrupted (likely a crash or power loss): Start uses the pre-crash CO +{0}{1}", Config.StepOnError, resumeHint), "WARN");
            }
        }
    }

    /// <summary>Startup steps run in order so boot-apply and the silent update check never race the editor refresh.</summary>
    private async Task RunStartupAsync()
    {
        try
        {
            await InitCoEditorAsync();
            if (IsDisposed) return;
            SyncAiServer();
            await OnAutostartShownAsync();
            if (IsDisposed) return;
            if (_startHidden) ShowBootReport();
            // Check silently; prompt only when an update is available. Skips itself once a resumed test runs.
            // In the tray it waits until the window is opened, except for a forced update.
            InitForcedUpdateTimer();
            if (AppSettings.Current.AutoCheckUpdate)
            {
                if (_startHidden) _updateCheckPending = true;
                await RunUpdateFlowAsync(manual: false, forcedOnly: _startHidden);
            }
        }
        catch (Exception e)
        {
            Log.Write(L.F("Startup error: {0}", e.Message), "ERROR");
        }
    }

    // UI construction

    private MonitorView? _monitorView;
    private readonly SideRail _sideRail = new();
    private Panel _workspaceHost = null!;
    private TableLayoutPanel _rootLayout = null!;
    private Panel _pageHost = null!;
    private const int MonitorH = 256; // Keeps CCD rows tall enough to show the VID row.
    private static readonly Size DesignSize = new(1420, 790);   // window size at 96 DPI and zoom 1
    private float _uiScale = 1f;      // Total layout scale (DPI x zoom).
    private float _zoom = Math.Max(1f, AppSettings.Current.WindowZoom);   // zoom chosen by dragging the border
    private (string Name, int Dpi, Rectangle WorkingArea)? _scaledScreen;   // screen the layout is scaled for
    private bool _inSizeMove;
    private bool _resizing;           // in a border drag; the layout waits until it ends
    private ResizePreview? _resizePreview;
    private readonly HeaderBar _headerBar = new() { Dock = DockStyle.Top, Height = 42 };
    private Control _pboPanel = null!;
    private Control _testingPanel = null!;
    private Control _loggingPanel = null!;

    private enum Page { Pbo, Testing, Memory, Logging }
    private Page? _currentPage;

    /// <summary>Scales the layout for DPI and for the screen the window last closed on, and centers it there.</summary>
    private void FitToScreen()
    {
        // Every control gets its own font before the DPI can change: WinForms then rescales all of them alike and
        // raises FontChanged, which custom-drawn controls rebuild their fonts from; inherited fonts skip that event.
        ScaleAllFonts(this, 1f);
        float dpi = DpiFactor();
        if (dpi > 1f)
            Scale(new SizeF(dpi, dpi));
        _uiScale = dpi;

        var screen = LastScreen() ?? Screen.FromControl(this);
        var wa = screen.WorkingArea;
        Location = wa.Location;   // takes that screen's DPI first (OnDpiChanged)
        ScaleForScreen(screen);
        Location = new Point(
            wa.Left + Math.Max(0, (wa.Width - Width) / 2),
            wa.Top + Math.Max(0, (wa.Height - Height) / 2));
    }

    private float DpiFactor()
    {
        float dpi = DeviceDpi / 96f;
        return dpi > 1.01f ? dpi : 1f;
    }

    /// <summary>Rescales the current layout for a screen: the chosen zoom, shrunk to fit the work area.
    /// Scale does not resize fonts, so font scaling is handled separately.</summary>
    private void ScaleForScreen(Screen screen)
    {
        _scaledScreen = ScreenState(screen);
        float target = TargetScale(screen);
        float rel = target / _uiScale;
        _uiScale = target;
        SyncDialogScale();
        // Set from the design size: WinForms caps a form at the size of the screen, so a relative step could start from less.
        SuspendLayout();
        Size = WindowSize(target);
        Padding = new Padding(Theme.Stroke(DpiFactor()));
        ResumeLayout(false);
        ApplyScale(rel, fonts: true);
    }

    private static Size WindowSize(float scale) =>
        new((int)Math.Round(DesignSize.Width * scale), (int)Math.Round(DesignSize.Height * scale));

    private (string, int, Rectangle) ScreenState(Screen screen) => (screen.DeviceName, DeviceDpi, screen.WorkingArea);

    /// <summary>Dialogs follow the extra screen scale; where the window is shrunk to a small screen they shrink only as far as
    /// each needs to fit (DpiForm.FitScreenScale).</summary>
    private void SyncDialogScale() => DpiForm.ScreenScale = Math.Max(1f, _uiScale / DpiFactor());

    /// <summary>Scales the contents of the window, already at its new size, by <paramref name="rel"/> to the current
    /// <see cref="_uiScale"/>, and sets the control fonts to that scale unless WinForms already scaled them.</summary>
    private void ApplyScale(float rel, bool fonts)
    {
        // Each font change would otherwise lay out its parent again; lay out the whole tree once at the end.
        SuspendLayoutTree(this);
        if (fonts)
            SetFontScale(this, _uiScale / rel, _uiScale);
        if (Math.Abs(rel - 1f) > 0.0005f)
            foreach (Control c in Controls) c.Scale(new SizeF(rel, rel));
        _memOcPage?.ResetGridColumns();
        ResumeLayoutTree(this);

        // Pre-size hidden pages to their final bounds so the first and every later switch triggers no resize or layout.
        PerformLayout();
        _workspaceHost.PerformLayout();
        _rootLayout.PerformLayout();
        if (_workspaceHost.DisplayRectangle is { Width: > 0, Height: > 0 } wsRect)
            _memoryPanel.Bounds = wsRect;
        if (_pageHost.DisplayRectangle is { Width: > 0, Height: > 0 } pageRect)
        {
            _testingPanel.Bounds = pageRect;
            _loggingPanel.Bounds = pageRect;
        }
    }

    /// <summary>Total layout scale for a screen: DPI x the chosen zoom, shrunk to fit the work area.
    /// The DPI is the window's, so it is called once the window is on that screen.</summary>
    private float TargetScale(Screen screen)
    {
        float dpi = DpiFactor();
        float zoom = Math.Min(_zoom, FitZoom(screen.WorkingArea, dpi));
        if (Math.Abs(zoom - 1f) <= 0.01f)
            zoom = 1f;
        return dpi * zoom;
    }

    /// <summary>Largest zoom at which the window fits the work area.</summary>
    private static float FitZoom(Rectangle wa, float dpi) =>
        Math.Min(wa.Width / (DesignSize.Width * dpi), wa.Height / (DesignSize.Height * dpi));

    /// <summary>Keeps a border drag at the default aspect ratio, between the default size (or the largest that fits)
    /// and the work area, anchored at the edge or corner opposite the one dragged; returns the resulting bounds.</summary>
    private Rectangle ConstrainSizing(int edge, IntPtr lParam)
    {
        const int WmszLeft = 1, WmszRight = 2, WmszTop = 3, WmszTopLeft = 4, WmszTopRight = 5, WmszBottom = 6, WmszBottomLeft = 7;
        var r = System.Runtime.InteropServices.Marshal.PtrToStructure<SizingRect>(lParam);
        float dpi = DpiFactor();
        float fit = FitZoom(Screen.FromControl(this).WorkingArea, dpi);
        float sw = (r.Right - r.Left) / (float)DesignSize.Width, sh = (r.Bottom - r.Top) / (float)DesignSize.Height;
        float s = edge is WmszLeft or WmszRight ? sw : edge is WmszTop or WmszBottom ? sh : Math.Max(sw, sh);
        s = Math.Clamp(s, dpi * Math.Min(1f, fit), dpi * Math.Max(1f, fit));
        int w = (int)Math.Round(DesignSize.Width * s), h = (int)Math.Round(DesignSize.Height * s);
        if (edge is WmszLeft or WmszTopLeft or WmszBottomLeft) r.Left = r.Right - w; else r.Right = r.Left + w;
        if (edge is WmszTop or WmszTopLeft or WmszTopRight) r.Top = r.Bottom - h; else r.Bottom = r.Top + h;
        System.Runtime.InteropServices.Marshal.StructureToPtr(r, lParam, false);
        return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct SizingRect { public int Left, Top, Right, Bottom; }

    /// <summary>Child controls cover the window edges, so mouse input near an edge is taken here: the cursor shows the
    /// resize arrow and a press starts a border drag.</summary>
    public bool PreFilterMessage(ref Message m)
    {
        const int WM_MOUSEMOVE = 0x0200, WM_LBUTTONDOWN = 0x0201, WM_SYSCOMMAND = 0x0112, SC_SIZE = 0xF000;
        if (m.Msg is not (WM_MOUSEMOVE or WM_LBUTTONDOWN) || _inSizeMove || _switchingScreen
            || WindowState != FormWindowState.Normal || !IsHandleCreated || GetAncestor(m.HWnd, 2) != Handle)   // GA_ROOT
            return false;
        int ht = BorderHitTest(Cursor.Position);
        if (ht == 0) return false;
        if (m.Msg == WM_MOUSEMOVE)
        {
            Cursor.Current = ht switch
            {
                10 or 11 => Cursors.SizeWE,
                12 or 15 => Cursors.SizeNS,
                13 or 17 => Cursors.SizeNWSE,
                _ => Cursors.SizeNESW,
            };
            return false;
        }
        // WM_NCLBUTTONDOWN with a border hit code is ignored: WS_SYSMENU without WS_THICKFRAME greys out Size.
        ReleaseCapture();
        SendMessage(Handle, WM_SYSCOMMAND, (IntPtr)(SC_SIZE | (ht - 9)), IntPtr.Zero);   // HTLEFT..HTBOTTOMRIGHT -> WMSZ_LEFT..WMSZ_BOTTOMRIGHT
        return true;
    }

    /// <summary>Resize hit-test code (HTLEFT..HTBOTTOMRIGHT) for a screen point in the window's edge band; 0 elsewhere.</summary>
    private int BorderHitTest(Point p)
    {
        const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;
        var b = Bounds;
        if (!b.Contains(p)) return 0;
        float dpi = DeviceDpi / 96f;
        int grip = (int)Math.Round(5 * dpi), corner = (int)Math.Round(12 * dpi);
        bool l = p.X < b.Left + grip, r = p.X >= b.Right - grip, t = p.Y < b.Top + grip, bt = p.Y >= b.Bottom - grip;
        bool lc = p.X < b.Left + corner, rc = p.X >= b.Right - corner, tc = p.Y < b.Top + corner, bc = p.Y >= b.Bottom - corner;
        if ((t && lc) || (l && tc)) return HTTOPLEFT;
        if ((t && rc) || (r && tc)) return HTTOPRIGHT;
        if ((bt && lc) || (l && bc)) return HTBOTTOMLEFT;
        if ((bt && rc) || (r && bc)) return HTBOTTOMRIGHT;
        return l ? HTLEFT : r ? HTRIGHT : t ? HTTOP : bt ? HTBOTTOM : 0;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

    /// <summary>A border drag ended: scales the layout and fonts to the new window size and keeps it as the zoom.</summary>
    private void FinishResize()
    {
        float s = Width / (float)DesignSize.Width;
        float rel = s / _uiScale;
        _uiScale = s;
        _zoom = Math.Max(1f, s / DpiFactor());
        SyncDialogScale();
        SendMessage(Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
        try
        {
            ResumeLayout(false);
            ApplyScale(rel, fonts: true);
        }
        finally
        {
            SendMessage(Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
            RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, 0x0001 | 0x0004 | 0x0080 | 0x0100 | 0x0400); // RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_UPDATENOW | RDW_FRAME
        }
    }

    /// <summary>Bounds of the given size centered on <paramref name="center"/>, kept inside <paramref name="wa"/>.</summary>
    private static Rectangle PlaceInside(Size size, Point center, Rectangle wa) => new(
        Math.Clamp(center.X - size.Width / 2, wa.Left, Math.Max(wa.Left, wa.Right - size.Width)),
        Math.Clamp(center.Y - size.Height / 2, wa.Top, Math.Max(wa.Top, wa.Bottom - size.Height)),
        size.Width, size.Height);

    private bool _switchingScreen;

    /// <summary>Rescales the layout once the window has been moved to another screen, or its screen got another DPI or
    /// work area, keeping its center inside the work area. An overlay zooms to the new bounds and cross-fades into the window while it is rescaled hidden.</summary>
    private async void RescaleIfScreenChanged()
    {
        if (_switchingScreen || _inSizeMove || _scaledScreen is not { } scaled || !Visible || WindowState != FormWindowState.Normal) return;
        var screen = Screen.FromControl(this);
        var state = ScreenState(screen);
        if (state == scaled) return;

        _switchingScreen = true;
        WindowZoom? zoom = null;
        bool cloaked = false;
        try
        {
            var center = new Point(Left + Width / 2, Top + Height / 2);
            var wa = screen.WorkingArea;
            float scale = TargetScale(screen), rel = scale / _uiScale;
            if (Math.Abs(rel - 1f) <= 0.005f)
            {
                _scaledScreen = state;
                if (state.Item1 != scaled.Name || state.Item2 != scaled.Dpi)
                    Location = PlaceInside(Size, center, wa).Location;
                return;
            }
            var target = PlaceInside(WindowSize(scale), center, wa);

            // The overlay animates on its own thread while this one rescales the cloaked window.
            zoom = WindowZoom.Start(Handle, Bounds, target);
            if (zoom != null)
            {
                cloaked = Cloak(true);
                if (!cloaked)
                {
                    zoom.Finish();
                    zoom = null;
                }
            }

            // Paint once at the new size instead of showing every intermediate layout.
            SendMessage(Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                ScaleForScreen(screen);
                Location = PlaceInside(Size, center, wa).Location;
            }
            finally
            {
                SendMessage(Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, 0x0001 | 0x0004 | 0x0080 | 0x0100 | 0x0400); // RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_UPDATENOW | RDW_FRAME
            }

            if (zoom != null)
            {
                zoom.Arrive(Bounds);
                await Task.WhenAny(zoom.Done, Task.Delay(1500));
                if (IsDisposed) return;
            }
            if (cloaked)
            {
                Cloak(false);
                cloaked = false;
            }
        }
        finally
        {
            if (cloaked) Cloak(false);
            zoom?.Finish();
            _switchingScreen = false;
            if (!IsDisposed) BeginInvoke(RescaleIfScreenChanged);   // the screen may have changed again meanwhile
        }
    }

    /// <summary>Hides or shows the window through DWM without changing its visibility or layout; false where unsupported.</summary>
    private bool Cloak(bool on)
    {
        if (!IsHandleCreated) return false;
        int value = on ? 1 : 0;
        try { return DwmSetWindowAttribute(Handle, 13, ref value, sizeof(int)) == 0; }   // DWMWA_CLOAK
        catch { return false; }
    }

    /// <summary>DPI that control fonts are created at (the primary screen's at sign-in); a control's font is scaled
    /// from it to the control's DPI once its handle exists.</summary>
    internal static readonly int SystemDpi = (int)GetDpiForSystem();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();

    /// <summary>The window moved to a screen at another DPI. WinForms has scaled the control fonts; scale the layout to
    /// match, keeping the extra screen scale until the move ends.</summary>
    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        e.Cancel = true;   // WinForms would resize only the window
        base.OnDpiChanged(e);
        float f = (float)e.DeviceDpiNew / e.DeviceDpiOld;
        _uiScale *= f;
        SyncDialogScale();
        bool visible = Visible;   // turning redraw back on would show a window hidden in the tray
        if (visible) SendMessage(Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
        try
        {
            Font = new Font(Font.FontFamily, Font.Size * f, Font.Style);   // a cancelled event leaves the form's own font
            // Size and position in one step: resized in place first, the window could fall back to the other screen's DPI.
            SuspendLayout();
            Bounds = e.SuggestedRectangle;
            Padding = new Padding(Theme.Stroke(DpiFactor()));
            ResumeLayout(false);
            ApplyScale(f, fonts: false);
        }
        finally
        {
            if (visible)
            {
                SendMessage(Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, 0x0001 | 0x0004 | 0x0080 | 0x0100 | 0x0400); // RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_UPDATENOW | RDW_FRAME
            }
        }
        // The scale of this screen may have been changed in Windows; a drag is handled when it ends.
        if (!_inSizeMove) BeginInvoke(RescaleIfScreenChanged);
    }

    /// <summary>Size the window takes at the new DPI. The system places SuggestedRectangle and continues a drag with it.</summary>
    protected override bool OnGetDpiScaledSize(int deviceDpiOld, int deviceDpiNew, ref Size desiredSize)
    {
        // Not from Size: the window may be capped at the size of the screen during a drag.
        desiredSize = WindowSize(_uiScale * deviceDpiNew / deviceDpiOld);
        return true;
    }

    private const int WM_SETREDRAW = 0x000B;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

    private static void SuspendLayoutTree(Control root)
    {
        root.SuspendLayout();
        foreach (Control c in root.Controls) SuspendLayoutTree(c);
    }

    /// <summary>Resumes children before their parent so each container lays out once with its children's new sizes.</summary>
    private static void ResumeLayoutTree(Control root)
    {
        foreach (Control c in root.Controls) ResumeLayoutTree(c);
        root.ResumeLayout(true);
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        // Drags are handled at WM_EXITSIZEMOVE; this catches Win+Shift+Arrow and monitor removal. Posted so a DPI
        // change from the same move has been applied first.
        if (!_inSizeMove && IsHandleCreated) BeginInvoke(RescaleIfScreenChanged);
    }

    /// <summary>The screen the window was on when last closed, if it is still connected.</summary>
    private static Screen? LastScreen()
    {
        if (AppSettings.Current.WindowCenter is not [int x, int y]) return null;
        var center = new Point(x, y);
        return Screen.AllScreens.FirstOrDefault(s => s.Bounds.Contains(center));
    }

    private void SaveWindowPlacement()
    {
        var b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        int[] center = { b.X + b.Width / 2, b.Y + b.Height / 2 };
        float zoom = _zoom > 1.005f ? MathF.Round(_zoom, 3) : 0f;
        if (AppSettings.Current.WindowCenter is { } old && old.SequenceEqual(center) && AppSettings.Current.WindowZoom == zoom) return;
        AppSettings.Current.WindowCenter = center;
        AppSettings.Current.WindowZoom = zoom;
        AppSettings.Current.Save();
    }

    /// <summary>Scales control fonts recursively because Scale only resizes the layout. Each control gets its handle
    /// first: without one it is still at the system DPI, and a font inherited at the window's DPI, once set as its own,
    /// would be scaled again when the handle is created.</summary>
    internal static void ScaleAllFonts(Control root, float s)
    {
        _ = root.Handle;
        foreach (Control c in root.Controls) ScaleAllFonts(c, s);
        root.Font = new Font(root.Font.FontFamily, Math.Max(1f, root.Font.Size * s), root.Font.Style);
    }

    /// <summary>Font size of a control at layout scale 1, and the font last set from it.</summary>
    private sealed class FontBase
    {
        public float Size;
        public Font? Applied;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, FontBase> FontBases = new();

    /// <summary>Sets every control's font to its size at scale 1 times <paramref name="to"/>, so repeated rescaling never
    /// drifts. A control seen for the first time, or whose font was replaced since (new controls, WinForms DPI scaling),
    /// is taken to be laid out at <paramref name="from"/>. Handles are created first, as in <see cref="ScaleAllFonts"/>.</summary>
    private static void SetFontScale(Control root, float from, float to)
    {
        _ = root.Handle;
        foreach (Control c in root.Controls) SetFontScale(c, from, to);
        var font = root.Font;
        var b = FontBases.GetValue(root, _ => new FontBase());
        if (!ReferenceEquals(b.Applied, font))
            b.Size = font.Size / from;
        float size = Math.Max(1f, b.Size * to);
        if (ReferenceEquals(b.Applied, font) && Math.Abs(font.Size - size) < 0.001f) return;
        root.Font = new Font(font.FontFamily, size, font.Style);
        b.Applied = root.Font;
    }

    private void BuildUi()
    {
        var rightShell = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            Margin = new Padding(0),
            Padding = new Padding(0),
        };

        _workspaceHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            Padding = new Padding(16, 10, 16, 14),
            Margin = new Padding(0),
        };

        var workspace = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Theme.Bg,
            Padding = new Padding(0),
            Margin = new Padding(0),
        };
        // Without a style the column auto-sizes to the widest content and can overflow the window.
        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, MonitorH));
        workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _rootLayout = workspace;

        var monitorArea = BuildMonitorArea();
        monitorArea.Margin = new Padding(0, 0, 0, 10);

        _pageHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Margin = new Padding(0) };
        _pboPanel = BuildPboPanel();
        _pboPanel.Dock = DockStyle.Fill;
        _testingPanel = BuildTestingPanel();
        _testingPanel.Dock = DockStyle.Fill;
        _memoryPanel = BuildMemoryPanel();
        _memoryPanel.Dock = DockStyle.Fill;
        _loggingPanel = BuildLogCard(_logBox, L.T("Full Run Log"), withActions: true);
        _loggingPanel.Dock = DockStyle.Fill;
        _pageHost.Controls.Add(_pboPanel);
        _pageHost.Controls.Add(_testingPanel);
        _pageHost.Controls.Add(_loggingPanel);

        workspace.Controls.Add(monitorArea, 0, 0);
        workspace.Controls.Add(_pageHost, 0, 1);

        // Keep _memoryPanel as a full-height sibling of _rootLayout so switching to/from Memory OC never resizes either.
        _workspaceHost.Controls.Add(workspace);
        _workspaceHost.Controls.Add(_memoryPanel);

        rightShell.Controls.Add(_workspaceHost);
        rightShell.Controls.Add(_headerBar); // Later Dock=Top claims the top edge of rightShell.

        Controls.Add(rightShell);
        Controls.Add(_sideRail); // Later Dock=Left claims the full height on the left edge.

        InitBootApplyToggle();
        _headerBar.NoteLinkClicked += OpenUrl;
        InitAnalysisPlugins();
        _sideRail.PboClicked += (_, _) => ShowPage(Page.Pbo);
        _sideRail.TestingClicked += (_, _) => ShowPage(Page.Testing);
        _sideRail.MemoryClicked += (_, _) => ShowPage(Page.Memory);
        _sideRail.LoggingClicked += (_, _) => ShowPage(Page.Logging);
        _sideRail.VersionShattered += (_, _) =>
        {
            _pboBiosStage1Armed = true;
            _sideRail.InfoHint = true;   // points to the next step in About
        };
        _sideRail.InfoClicked += (_, _) =>
        {
            _sideRail.InfoHint = false;
            OpenTool("about", BuildInfoDialog);
        };
        _sideRail.SettingsClicked += (_, _) => OpenTool("settings", BuildSettingsDialog);
        _sideRail.UpdateClicked += (_, _) => _ = RunUpdateFlowAsync(manual: true);
        _sideRail.SponsorClicked += (_, _) => OpenTool("sponsor", BuildSponsorDialog);

        ShowPage(Page.Pbo);
    }

    private readonly Dictionary<string, DpiForm> _tools = new();   // open windows that leave the main window usable

    /// <summary>Opens a window beside the main window, or brings the one already open to the front.</summary>
    private void OpenTool(string key, Func<DpiForm?> build)
    {
        if (_tools.TryGetValue(key, out var open))
        {
            open.BringForward();
            return;
        }
        if (build() is not { } window) return;
        _tools[key] = window;
        window.Disposed += (_, _) =>
        {
            _tools.Remove(key);
            if (!IsDisposed) SyncMonitorPolling();
        };
        window.ShowModeless(this);
    }

    /// <summary>The Per-Core Limit window keeps processor idle off and can change the limit at any time, so no test or
    /// measurement runs beside it.</summary>
    private bool LimitWindowOpen => _tools.ContainsKey("limit");

    private bool BlockedByLimitWindow(string title)
    {
        if (!LimitWindowOpen) return false;
        ThemedDialog.Show(this, L.T("Close the Per-Core Limit window first."), title);
        return true;
    }

    private const int PboFooterH = 26;

    /// <summary>Builds the PBO tuning page with CO, CS, PBO limits, attribution, and a live log sidebar.</summary>
    private Control BuildPboPanel()
    {
        var page = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Bg,
            Margin = new Padding(0),
        };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 800));
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 0, 6, 0),
        };
        // An auto-sized column would widen with its content a little on every DPI change.
        left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));        // CO | CS
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));         // PBO limits & Scalar
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, PboFooterH)); // Attribution

        var coCs = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 0, 0, 8),
        };
        coCs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 418));
        coCs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        coCs.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var coCard = BuildCoCard();
        coCard.Margin = new Padding(0, 0, 6, 0);
        var csCard = BuildCsCard();
        csCard.Margin = new Padding(6, 0, 0, 0);
        coCs.Controls.Add(coCard, 0, 0);
        coCs.Controls.Add(csCard, 1, 0);

        var credit = new Label
        {
            Text = L.T("Curve Optimizer / Curve Shaper are implemented with code from the open-source projects ZenStates-Core / SMUDebugTool"),
            Dock = DockStyle.Fill,
            ForeColor = Theme.TextLo,
            BackColor = Theme.Bg,
            Font = new Font(Theme.FontFamily, 8.5F),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(2, 0, 0, 0),
        };

        left.Controls.Add(coCs, 0, 0);
        left.Controls.Add(BuildParamBar(), 0, 1);
        left.Controls.Add(credit, 0, 2);

        var logCard = BuildLogCard(_logBoxPbo, L.T("Run Log"), withActions: false);
        logCard.Padding = new Padding(14, 10, 14, 12);

        page.Controls.Add(left, 0, 0);
        if (AppSettings.Current.PboBiosUnlocked)
        {
            var right = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Theme.Bg,
                Margin = new Padding(6, 0, 0, 0),
            };
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));        // Run Log
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));         // Write to BIOS bar
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, PboFooterH)); // Aligns with attribution row

            logCard.Margin = new Padding(0, 0, 0, 8);
            right.Controls.Add(logCard, 0, 0);
            right.Controls.Add(BuildPboBiosBar(), 0, 1);
            page.Controls.Add(right, 1, 0);
        }
        else
        {
            logCard.Margin = new Padding(6, 0, 0, 0);
            page.Controls.Add(logCard, 1, 0);
        }
        return page;
    }

    /// <summary>Builds the TESTING page with configuration console on the left and measurement results on the right.</summary>
    private Control BuildTestingPanel()
    {
        var cfg = BuildConfigCard();
        var results = NewCard();
        results.Padding = new Padding(16, 12, 16, 12);

        InitMeasureButtons();
        _resultsPanel.HeaderActions.Controls.Add(_scbBtn);
        _resultsPanel.HeaderActions.Controls.Add(_alignBtn);
        _resultsPanel.HeaderActions.Controls.Add(_resultsPanel.ChartButton);
        _tips.SetToolTip(_resultsPanel.ChartButton, L.T("Show the last completed voltage alignment in a separate window"));
        results.Controls.Add(_resultsPanel);

        var top = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Bg,
            Margin = new Padding(0),
        };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 417));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        cfg.Margin = new Padding(0, 0, 5, 0);
        results.Margin = new Padding(5, 0, 0, 0);
        top.Controls.Add(cfg, 0, 0);
        top.Controls.Add(results, 1, 0);
        return top;
    }

    /// <summary>Switches the content page; the monitor is hidden on the MEMORY page.</summary>
    private PageFade? _pageFade;

    private void ShowPage(Page page)
    {
        if (_currentPage == page) return;
        bool switchingMemory = _currentPage.HasValue && ((_currentPage == Page.Memory) != (page == Page.Memory));
        var panel = page switch { Page.Testing => _testingPanel, Page.Memory => _memoryPanel, Page.Logging => _loggingPanel, _ => _pboPanel };

        // Fade only the area that actually changes: skip the monitor bar when switching between PBO / Testing / Logging.
        PageFade? fade = null;
        if (_currentPage.HasValue && Visible && WindowState != FormWindowState.Minimized && ActiveForm == this)
        {
            _pageFade?.Close();
            fade = PageFade.FromScreen(switchingMemory ? _workspaceHost : _pageHost);
            if (fade != null)
            {
                _pageFade = fade;
                fade.FormClosed += (_, _) => { if (_pageFade == fade) _pageFade = null; };
                fade.Cover(this);
            }
        }

        Control revealTarget;
        if (page == Page.Memory)
        {
            _memoryPanel.Visible = true;
            _memoryPanel.BringToFront();
            _rootLayout.Visible = false;
            revealTarget = _memoryPanel;
        }
        else
        {
            _pboPanel.Visible = page == Page.Pbo;
            _testingPanel.Visible = page == Page.Testing;
            _loggingPanel.Visible = page == Page.Logging;
            panel.BringToFront();
            if (!_rootLayout.Visible)
            {
                _rootLayout.Visible = true;
                _rootLayout.BringToFront();
            }
            _memoryPanel.Visible = false;
            revealTarget = switchingMemory ? _rootLayout : panel;
        }

        _currentPage = page;
        _sideRail.SetActivePage((int)page);
        _headerBar.PageTitle = page switch
        {
            Page.Testing => L.T("Stability Test"),
            Page.Memory => L.T("Memory OC"),
            Page.Logging => L.T("Run Log"),
            _ => L.T("PBO Tuning"),
        };
        if (page == Page.Memory)
            _headerBar.SetPageNote(L.T("Memory OC powered by Cat-girl-memoryOC"), CoDevHandle, CoDevDouyinUrl);
        else
            _headerBar.SetPageNote(null, null, null);

        fade?.Reveal(revealTarget);
    }

    /// <summary>Builds the persistent telemetry deck (or an error card if hardware initialization failed).</summary>
    private Control BuildMonitorArea()
    {
        try
        {
            _monitorView = new MonitorView(_headerBar, _sideRail) { Dock = DockStyle.Fill, Margin = new Padding(0) };
            _monitorView.FreqLimitClick += OpenFreqLimit;
            _monitorView.Sampled += s => _testReport?.AddSample(s);
            _monitorView.Sampled += RecordStressCoverage;
            var monitor = _monitorView;
            monitor.HtfTestClick += () => OpenTool("htf", () => HtfTestDialog.Create(monitor,
                () => LimitWindowOpen ? L.T("Close the Per-Core Limit window first.")
                    : !Work.CanStart || !_editorsReady ? L.T("A test or measurement is running; use Watch only.") : null,
                cts => _manualRun = cts));
            return _monitorView;
        }
        catch (Exception ex)
        {
            var errCard = NewCard();
            errCard.Margin = new Padding(0);
            errCard.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Theme.Warn,
                BackColor = Theme.Surface,
                TextAlign = ContentAlignment.MiddleCenter,
                Text = L.T("Monitor initialization failed: ") + ex.Message,
            });
            return errCard;
        }
    }

    private void OpenFreqLimit(int ccd)
    {
        if (!LimitWindowOpen && !Work.CanStart)
        {
            ThemedDialog.Show(this, L.T("Cannot change the frequency limit while a test, measurement or write is running."),
                L.F("CCD{0} Per-Core Limit", ccd));
            return;
        }
        OpenTool("limit", () => FreqLimitDialog.Create(_monitorView, ccd, () => !Work.CanStart, cts => _manualRun = cts));
    }

    private Control BuildConfigCard()
    {
        var card = NewCard();
        card.Margin = new Padding(0);
        card.Padding = new Padding(16, 12, 16, 12);

        // Scroll on high-DPI screens instead of clipping Start/Stop.
        var body = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Surface,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(0),
        };

        static Panel SectionDivider() => new()
        {
            Size = new Size(TestRowWidth, 1),
            BackColor = Theme.Border,
            Margin = new Padding(0, 9, 0, 8),
        };

        var modeTitle = new Label { Text = L.T("Single Test"), AutoSize = true, ForeColor = Theme.TextLo, BackColor = Theme.Surface, Margin = new Padding(0, 2, 0, 5), Font = new Font(Theme.FontFamily, 9.5F, FontStyle.Bold) };

        _modeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _modeCombo.FlatStyle = FlatStyle.Flat;
        _modeCombo.Width = TestRowWidth;
        _modeCombo.BackColor = Theme.SurfaceAlt;
        _modeCombo.ForeColor = Theme.TextHi;
        _modeCombo.Font = new Font(Theme.FontFamily, 9.5F);
        _modeCombo.Margin = new Padding(0);
        DarkCombo.Apply(_modeCombo);
        foreach (var opt in ModeOptions) _modeCombo.Items.Add(opt.display);
        _modeCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_modeCombo.SelectedIndex < 0) return;
            _selectedMode = ModeOptions[_modeCombo.SelectedIndex].mode;
            RestyleModeButtons();
        };
        var fields = new FlowLayoutPanel { AutoSize = true, BackColor = Theme.Surface, WrapContents = false, Margin = new Padding(0, 6, 0, 0) };
        AddFieldPair(fields, L.T("Sec/round"), _durationBox, 66);
        AddFieldPair(fields, L.T("Rounds"), _roundsBox, 60);
        _durationBox.Text = _durationSeconds.ToString();
        _roundsBox.Text = _singleRounds.ToString();

        var comboTitle = new Label { Text = L.T("Multi-Test"), AutoSize = true, ForeColor = Theme.TextLo, BackColor = Theme.Surface, Margin = new Padding(0, 0, 0, 5), Font = new Font(Theme.FontFamily, 9.5F, FontStyle.Bold) };
        const int modeGap = 8;
        _multiSetBtn = BuildMenuButton(L.T("Set the tests, rounds and time per round of the sequential and combined tests"), ShowMultiTestDialog);
        int modeBtnWidth = (TestRowWidth - _multiSetBtn.Width - 2 * modeGap) / 2;
        _seqBtn = MakeModeButton(L.T("Sequential"), "SEQ", modeBtnWidth, SeqTip());
        _comboBtn = MakeModeButton(L.T("Combined"), "COMBO", TestRowWidth - _multiSetBtn.Width - 2 * modeGap - modeBtnWidth, ComboTip());
        _seqBtn.Margin = new Padding(0, 0, modeGap, 0);
        _comboBtn.Margin = new Padding(0, 0, modeGap, 0);
        var modeRow = new FlowLayoutPanel { AutoSize = true, BackColor = Theme.Surface, WrapContents = false, Margin = new Padding(0) };
        modeRow.Controls.Add(_seqBtn);
        modeRow.Controls.Add(_comboBtn);
        modeRow.Controls.Add(_multiSetBtn);

        var adjTitle = new Label { Text = L.T("CO Adjustment"), AutoSize = true, ForeColor = Theme.TextLo, BackColor = Theme.Surface, Margin = new Padding(0, 0, 0, 5), Font = new Font(Theme.FontFamily, 9.5F, FontStyle.Bold) };
        const int adjGap = 8;
        _stepSetBtn = BuildMenuButton(L.T("Set the CO step backed off in auto mode"), ShowStepDialog);
        int adjBtnWidth = (TestRowWidth - _stepSetBtn.Width - 2 * adjGap) / 2;
        _autoAdjBtn = MakeAdjustButton(L.T("Auto"), true, AutoAdjustTip());
        _manualAdjBtn = MakeAdjustButton(L.T("Manual"), false, L.T("Errors are only reported"));
        _autoAdjBtn.Width = adjBtnWidth;
        _manualAdjBtn.Width = TestRowWidth - _stepSetBtn.Width - 2 * adjGap - adjBtnWidth;
        _autoAdjBtn.Margin = new Padding(0, 0, adjGap, 0);
        _manualAdjBtn.Margin = new Padding(0, 0, adjGap, 0);
        _stepSetBtn.Margin = new Padding(0);
        var adjRow = new FlowLayoutPanel { AutoSize = true, BackColor = Theme.Surface, WrapContents = false, Margin = new Padding(0) };
        adjRow.Controls.Add(_autoAdjBtn);
        adjRow.Controls.Add(_manualAdjBtn);
        adjRow.Controls.Add(_stepSetBtn);

        var scopeTitle = new Label { Text = L.T("Test Scope"), AutoSize = true, ForeColor = Theme.TextLo, BackColor = Theme.Surface, Margin = new Padding(0, 0, 0, 5), Font = new Font(Theme.FontFamily, 9.5F, FontStyle.Bold) };
        var scopeRow1 = BuildScopeRow(new (string, string, string)[]
        {
            (L.T("All cores"), "ALL", L.T("All cores are stress tested")),
            (L.T("Custom…"), "CUSTOM", L.T("Pick the physical cores to stress test")),
        });
        var scopeRow2 = BuildCcdScopeRow();
        if (scopeRow2 != null) scopeRow1.Margin = new Padding(0, 0, 0, 6);

        // Divider + primary Start / Stop actions docked at the bottom.
        var bottomDock = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 56,
            BackColor = Theme.Surface,
            Padding = new Padding(0, 6, 0, 0),
        };
        var dividerHost = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 1,
            BackColor = Theme.Surface,
            WrapContents = false,
            Margin = new Padding(0),
            Padding = new Padding(0),
        };
        var bottomDivider = SectionDivider();
        bottomDivider.Margin = new Padding(0);
        dividerHost.Controls.Add(bottomDivider);
        const int runGap = 10;
        int stopWidth = 124;
        int startWidth = TestRowWidth - stopWidth - runGap;
        var runRow = new FlowLayoutPanel
        {
            AutoSize = true,
            BackColor = Theme.Surface,
            WrapContents = false,
            Dock = DockStyle.Bottom,
            Padding = new Padding(0),
        };
        _startBtn.Normal = Theme.Accent;
        _startBtn.Hover = Theme.AccentHover;
        _startBtn.Outline = Color.Empty;
        _startBtn.ForeColor = Theme.AccentText;
        _startBtn.Radius = 8;
        _startBtn.Font = new Font(Theme.FontFamily, 10F, FontStyle.Bold);
        _startBtn.Size = new Size(startWidth, 36);
        _stopBtn.Size = new Size(stopWidth, 36);
        _stopBtn.Radius = 8;
        _stopBtn.Normal = Theme.SurfaceAlt;
        _stopBtn.Hover = Theme.Danger;
        _stopBtn.ForeColor = Theme.TextHi;
        _stopBtn.Font = new Font(Theme.FontFamily, 9.5F, FontStyle.Bold);
        _startBtn.Margin = new Padding(0, 0, runGap, 0);
        _stopBtn.Margin = new Padding(0);
        _stopBtn.Enabled = false;
        _startBtn.Click += StartTest;
        _stopBtn.Click += StopTest;
        runRow.Controls.Add(_startBtn);
        runRow.Controls.Add(_stopBtn);
        bottomDock.Controls.Add(runRow);
        bottomDock.Controls.Add(dividerHost);

        body.Controls.Add(modeTitle);
        body.Controls.Add(_modeCombo);
        body.Controls.Add(fields);
        body.Controls.Add(SectionDivider());
        body.Controls.Add(comboTitle);
        body.Controls.Add(modeRow);
        body.Controls.Add(SectionDivider());
        body.Controls.Add(adjTitle);
        body.Controls.Add(adjRow);
        body.Controls.Add(SectionDivider());
        body.Controls.Add(scopeTitle);
        body.Controls.Add(scopeRow1);
        if (scopeRow2 != null) body.Controls.Add(scopeRow2);

        SelectMode(_selectedMode);
        RestyleAdjustButtons();
        RestyleScopeButtons();

        // Dock order keeps title at the top, divider + Start/Stop row fixed at the bottom, and body between them.
        card.Controls.Add(body);
        card.Controls.Add(bottomDock);
        card.Controls.Add(SectionTitle(L.T("Test Settings")));
        return card;
    }

    /// <summary>Builds one row of equally sized scope buttons.</summary>
    private FlowLayoutPanel BuildScopeRow(IReadOnlyList<(string text, string tag, string tip)> specs)
    {
        const int gap = 6;
        int w = (TestRowWidth - gap * (specs.Count - 1)) / specs.Count;
        var row = new FlowLayoutPanel { AutoSize = true, BackColor = Theme.Surface, WrapContents = false, Margin = new Padding(0, 0, 0, 2) };
        for (int i = 0; i < specs.Count; i++)
        {
            // The last button takes the division remainder so every row ends at TestRowWidth.
            int bw = i < specs.Count - 1 ? w : TestRowWidth - (w + gap) * (specs.Count - 1);
            var b = MakeScopeButton(specs[i].text, specs[i].tag, bw, specs[i].tip);
            b.Margin = new Padding(0, 0, i < specs.Count - 1 ? gap : 0, 0);
            row.Controls.Add(b);
        }
        return row;
    }

    /// <summary>Builds CCD scope buttons; returns null for a single-CCD CPU.</summary>
    private FlowLayoutPanel? BuildCcdScopeRow()
    {
        int ccds = CoreTopology.CcdCount;
        if (ccds <= 1) return null;

        var specs = new List<(string, string, string)>();
        for (int c = 0; c < ccds; c++)
        {
            // Use SMU slot IDs in tooltips so they match the CO editor; OS core IDs can differ.
            var cores = CoreTopology.PhysicalCoresOfCcd(c)
                .Select(RyzenSmu.OsCoreToSlot).OrderBy(x => x).ToList();
            specs.Add(($"CCD{c}", $"CCD{c}",
                L.F("Stress CCD{0} only (physical cores {1})\nWith the other CCD idle, the tested CCD gets the whole power budget\nand runs faster than under an all-core load, so results don't carry over to all cores", c, CoreList(cores))));
        }
        specs.Add((L.T("Each CCD"), "EACH",
            L.T("Runs the full rounds on each CCD in turn (CCD0 → CCD1 …)")));
        return BuildScopeRow(specs);
    }

    private static string CoreList(IEnumerable<int> cores) => string.Join(", ", cores);

    /// <summary>Changes the test scope; cancelling custom selection preserves the current scope.</summary>
    private PillButton MakeScopeButton(string text, string tag, int width, string tip)
    {
        var b = new PillButton
        {
            Text = text,
            Tag = tag,
            Font = new Font(Theme.FontFamily, 9.25F),
            Height = 30,
            Width = width,
            Radius = 8,
            AutoSize = false,
            BackColor = Theme.Surface,
            Normal = Theme.SurfaceAlt,
            Hover = Theme.SurfaceHover,
            ForeColor = Theme.TextMid,
            Margin = new Padding(0, 0, 0, 2),
        };
        _tips.SetToolTip(b, tip);
        b.Click += (_, _) =>
        {
            if (tag == "CUSTOM")
            {
                if (!PromptCustomCores()) return;
                _testScope = "CUSTOM";
            }
            else if (tag.StartsWith("CCD"))
            {
                _testScope = "CCD";
                _scopeCcd = int.Parse(tag[3..]);
            }
            else
            {
                _testScope = tag;   // ALL / EACH
            }
            RestyleScopeButtons();
        };
        _scopeBtns.Add(b);
        return b;
    }

    private static readonly Color ChoiceActiveBg = Color.FromArgb(0x10, 0x28, 0x1E);
    private static readonly Color ChoiceActiveHover = Color.FromArgb(0x16, 0x35, 0x28);
    private static readonly Color ChoiceActiveText = Color.FromArgb(0x4A, 0xDE, 0x80);

    private static void StyleChoicePill(PillButton? b, bool selected)
    {
        if (b == null) return;
        b.Normal = selected ? ChoiceActiveBg : Theme.SurfaceAlt;
        b.Hover = selected ? ChoiceActiveHover : Theme.SurfaceHover;
        b.Outline = selected ? Theme.Success : Color.Empty;
        b.ForeColor = selected ? ChoiceActiveText : Theme.TextMid;
        b.Invalidate();
    }

    private void RestyleScopeButtons()
    {
        string active = _testScope switch
        {
            "CCD" => $"CCD{_scopeCcd}",
            _ => _testScope,
        };
        foreach (var b in _scopeBtns)
            StyleChoicePill(b, (string)b.Tag! == active);
    }

    /// <summary>Selects physical cores, excluding fused-off slots; requires at least one selection.</summary>
    private bool PromptCustomCores()
    {
        int slots = _coSlotCount > 0 ? _coSlotCount : RyzenSmu.SlotCount;
        if (slots <= 0) { ThemedDialog.Show(this, L.T("Cannot read the core topology, so a custom scope is unavailable."), L.T("Notice")); return false; }

        using var dlg = new DpiForm
        {
            Text = L.T("Select Cores"),
            TitleIcon = TitleGlyph.Settings,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = Theme.Surface,
            ForeColor = Theme.TextHi,
            Font = new Font(Theme.FontFamily, 9F),
        };
        dlg.HandleCreated += (_, _) => DarkTitleBar.Apply(dlg.Handle);

        int rows = (slots + 1) / 2;
        var grid = new TableLayoutPanel
        {
            ColumnCount = 2,
            RowCount = rows,
            AutoSize = true,
            BackColor = Theme.Surface,
            Padding = new Padding(14, 12, 14, 4),
        };
        var boxes = new CheckBox[slots];
        for (int i = 0; i < slots; i++)
        {
            bool disabled = RyzenSmu.IsSlotDisabled(i);
            var cb = new CheckBox
            {
                Text = L.F("Core {0}", i) + (disabled ? L.T(" (disabled)") : ""),
                AutoSize = true,
                Enabled = !disabled,
                Checked = !disabled && (_customCores.Count == 0 || _customCores.Contains(i)),
                ForeColor = disabled ? Theme.TextLo : Theme.TextHi,
                BackColor = Theme.Surface,
                Margin = new Padding(6, 4, 18, 4),
            };
            boxes[i] = cb;
            grid.Controls.Add(cb, i / rows, i % rows);
        }

        var okBtn = Primary(L.T("OK"));
        okBtn.Size = new Size(92, 32);
        okBtn.Radius = 8;
        okBtn.BackColor = Theme.Surface;
        okBtn.DialogResult = DialogResult.OK;
        okBtn.Margin = new Padding(0);
        var cancelBtn = Ghost(L.T("Cancel"));
        cancelBtn.Size = new Size(88, 32);
        cancelBtn.Radius = 8;
        cancelBtn.BackColor = Theme.Surface;
        cancelBtn.DialogResult = DialogResult.Cancel;
        cancelBtn.Margin = new Padding(8, 0, 0, 0);
        var btnRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Anchor = AnchorStyles.Right, FlowDirection = FlowDirection.LeftToRight, BackColor = Theme.Surface, Margin = new Padding(14, 6, 14, 14) };
        btnRow.Controls.Add(okBtn);
        btnRow.Controls.Add(cancelBtn);

        // Keep the checkboxes and dialog buttons in one layout so they cannot overlap.
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Theme.Surface,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(grid, 0, 0);
        layout.Controls.Add(btnRow, 0, 1);
        dlg.Controls.Add(layout);
        dlg.AcceptButton = okBtn;
        dlg.CancelButton = cancelBtn;
        dlg.AutoSize = true;
        dlg.AutoSizeMode = AutoSizeMode.GrowAndShrink;

        if (dlg.ShowDialog(this) != DialogResult.OK) return false;

        var picked = new List<int>();
        for (int i = 0; i < slots; i++)
            if (boxes[i].Enabled && boxes[i].Checked) picked.Add(i);

        if (picked.Count == 0)
        {
            ThemedDialog.Show(this, L.T("Select at least one core."), L.T("Notice"));
            return false;
        }
        _customCores = picked;
        return true;
    }

    /// <summary>Switches between automatic backoff and manual adjustment.</summary>
    private PillButton MakeAdjustButton(string text, bool auto, string tip)
    {
        var b = new PillButton
        {
            Text = text,
            Tag = auto,
            Font = new Font(Theme.FontFamily, 9.25F),
            Height = 30,
            Width = TestRowWidth,
            Radius = 8,
            AutoSize = false,
            BackColor = Theme.Surface,
            Normal = Theme.SurfaceAlt,
            Hover = Theme.SurfaceHover,
            ForeColor = Theme.TextMid,
            Margin = new Padding(0, 0, 0, 2),
        };
        _tips.SetToolTip(b, tip);
        b.Click += (_, _) => { _autoAdjust = auto; RestyleAdjustButtons(); };
        return b;
    }

    private void RestyleAdjustButtons()
    {
        foreach (var b in new[] { _autoAdjBtn, _manualAdjBtn })
            if (b != null) StyleChoicePill(b, (bool)b.Tag! == _autoAdjust);
    }

    /// <summary>Reports a manual-mode error without changing CO offsets.</summary>
    private void NotifyManualError(List<int> crashedPhysical)
    {
        string cores = crashedPhysical.Count > 0
            ? string.Join(", ", crashedPhysical)
            : L.T("unknown (y-cruncher crashed)");
        Ui(() =>
        {
            SetStatus(L.F("Manual mode: physical cores [{0}] failed, CO not adjusted", cores), Theme.Danger);
            if (AppSettings.Current.ExpertMode || AiTestRunning) return;
            ThemedDialog.Show(this,
                L.F("An error was detected and the test stopped.\n\nFailing physical cores: {0}\n\n" +
                    "Manual mode is on, so CO was not changed. Adjust CO on the PBO Tuning page, then start the test again.", cores),
                L.T("Manual mode · error detected"));
        });
    }

    /// <summary>Selects sequential or combined test mode.</summary>
    private PillButton MakeModeButton(string text, string mode, int width, string tip)
    {
        var b = new PillButton
        {
            Text = text,
            Tag = mode,
            Font = new Font(Theme.FontFamily, 9.25F),
            Height = 30,
            Width = width,
            Radius = 8,
            AutoSize = false,
            BackColor = Theme.Surface,
            Normal = Theme.SurfaceAlt,
            Hover = Theme.SurfaceHover,
            ForeColor = Theme.TextMid,
            Margin = new Padding(0, 0, 0, 2),
        };
        _tips.SetToolTip(b, tip);
        b.Click += (_, _) => { _selectedMode = mode; RestyleModeButtons(); };
        return b;
    }

    private void RestyleModeButtons()
    {
        foreach (var b in new[] { _seqBtn, _comboBtn })
            if (b != null) StyleChoicePill(b, (string)b.Tag! == _selectedMode);
    }

    /// <summary>Builds the about dialog opened from the title bar.</summary>
    private DpiForm BuildInfoDialog()
    {
        _pboBiosRestartPending = false;
        var asm = typeof(MainForm).Assembly;
        string buildDate = asm
            .GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
            .Cast<System.Reflection.AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "BuildDate")?.Value ?? "?";
        string copyright = asm.GetCustomAttributes(typeof(System.Reflection.AssemblyCopyrightAttribute), false)
            .Cast<System.Reflection.AssemblyCopyrightAttribute>().FirstOrDefault()?.Copyright ?? "";

        var dialog = new DpiForm
        {
            Text = L.T("About AMD Ryzen PBO Studio"),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = Theme.Surface,
            ForeColor = Theme.TextHi,
            Font = new Font(Theme.FontFamily, 10F),
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };
        dialog.HandleCreated += (_, _) => DarkTitleBar.Apply(dialog.Handle);

        const int contentWidth = 480;
        var content = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = Theme.Surface,
            Padding = new Padding(28, 20, 28, 16),
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, contentWidth));

        // Anchor None centers each row in the fixed-width column.
        Label Line(string text, float size, Color color, bool bold = false, int top = 0)
        {
            var lbl = new Label
            {
                Text = text,
                AutoSize = true,
                Anchor = AnchorStyles.None,
                ForeColor = color,
                BackColor = Theme.Surface,
                Font = new Font(Theme.FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular),
                Margin = new Padding(0, top, 0, 2),
            };
            content.Controls.Add(lbl);
            return lbl;
        }

        PillButton LinkButton(string text, string url)
        {
            var b = new PillButton
            {
                Text = text,
                Size = new Size(170, 36),
                Radius = 8,
                Font = new Font(Theme.FontFamily, 10F),
                BackColor = Theme.Surface,
                Normal = Theme.SurfaceAlt,
                Hover = Theme.SurfaceHover,
                Outline = Theme.Border,
                ForeColor = Theme.TextHi,
                Margin = new Padding(4, 0, 4, 0),
            };
            b.Click += (_, _) => OpenUrl(url);
            return b;
        }

        var titleLbl = Line("AMD Ryzen PBO Studio", 20F, Theme.Accent, bold: true);
        int aboutClicks = 0;
        titleLbl.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left || !_pboBiosStage1Armed || AppSettings.Current.PboBiosUnlocked) return;
            if (++aboutClicks < 5) return;
            AppSettings.Current.PboBiosUnlocked = true;
            AppSettings.Current.Save();
            _pboBiosRestartPending = true;
            dialog.Close();
        };
        Line(L.F("{0} · Build {1}", HeaderBar.DisplayVersion, buildDate), 9.5F, Theme.TextLo);

        var links = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.None,
            BackColor = Theme.Surface,
            Margin = new Padding(0, 14, 0, 0),
        };
        links.Controls.Add(LinkButton(L.T("Project page"), Updater.HomePage));
        content.Controls.Add(links);

        content.Controls.Add(new Panel
        {
            Size = new Size(contentWidth - 40, 1),
            Anchor = AnchorStyles.None,
            BackColor = Theme.Border,
            Margin = new Padding(0, 20, 0, 4),
        });

        LinkLabel LinkLine(string text, int start, int length, string url)
        {
            var link = new LinkLabel
            {
                Text = text,
                LinkArea = new LinkArea(start, length),
                AutoSize = true,
                Anchor = AnchorStyles.None,
                ForeColor = Theme.TextHi,
                BackColor = Theme.Surface,
                Font = new Font(Theme.FontFamily, 10.5F),
                LinkColor = Theme.AccentHover,
                ActiveLinkColor = Theme.Accent,
                VisitedLinkColor = Theme.AccentHover,
                LinkBehavior = LinkBehavior.HoverUnderline,
                Margin = new Padding(0, 0, 0, 2),
            };
            link.LinkClicked += (_, _) => OpenUrl(url);
            content.Controls.Add(link);
            return link;
        }

        Line(L.T("Developer"), 16F, Theme.Accent, bold: true, top: 10);
        const string devName = "lengmo23 (", devHandle = "@冷漠OC";
        LinkLine(devName + devHandle + ")", devName.Length, devHandle.Length, DouyinUrl);

        // Co-developer and special thanks share two left-aligned columns (name, role) so their rows line up;
        // the blocks sit 28 px right of center (a left margin of twice that).
        Label PairCell(string text, int right) => new()
        {
            Text = text.Trim(),
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            ForeColor = Theme.TextHi,
            BackColor = Theme.Surface,
            Font = new Font(Theme.FontFamily, 10.5F),
            Margin = new Padding(0, 0, right, 2),
        };
        var coRow = (PairCell(CoDevHandle, 18), PairCell(L.T(" (Memory OC)"), 0));
        var thankRows = new[]
        {
            (PairCell("@古腾古腾咕咚咚", 18), PairCell(L.T(" (core design guidance)"), 0)),
            (PairCell("@记性差", 18), PairCell(L.T(" (Per-Core Limit)"), 0)),
            (PairCell("@阿肝", 18), PairCell(L.T(" (feature ideas and testing)"), 0)),
            (PairCell("@Yee", 18), PairCell(L.T(" (core software testing)"), 0)),
        };
        var allRows = thankRows.Prepend(coRow).ToArray();
        // Room for text that comes out wider than its scale when the dialog is shrunk; the margins below make up for it.
        const int Slack = 8;
        int nameW = allRows.Max(r => DpiForm.DesignPx(r.Item1.PreferredSize.Width) + r.Item1.Margin.Horizontal);
        foreach (var (name, _) in allRows) name.Margin = new Padding(0, 0, name.Margin.Right - Slack, name.Margin.Bottom);
        int roleW = allRows.Max(r => DpiForm.DesignPx(r.Item2.PreferredSize.Width) + r.Item2.Margin.Horizontal) + Slack;
        TableLayoutPanel Pairs(IEnumerable<(Label Name, Label Role)> rows)
        {
            var t = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                Anchor = AnchorStyles.None,
                BackColor = Theme.Surface,
                Margin = new Padding(56 + Slack, 0, 0, 0),
            };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, nameW));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, roleW));
            foreach (var (name, role) in rows)
            {
                t.Controls.Add(name);
                t.Controls.Add(role);
            }
            return t;
        }

        Line(L.T("Co-developer"), 16F, Theme.Accent, bold: true, top: 14);
        content.Controls.Add(Pairs(new[] { coRow }));

        // Heading centered like the others, with a small grey note after it: an empty cell as wide as the note
        // on the left keeps the heading itself in the middle. Bottoms aligned.
        var thanksNote = new Label
        {
            Text = L.T(" (in no particular order)").Trim(),
            AutoSize = true,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
            ForeColor = Theme.TextLo,
            BackColor = Theme.Surface,
            Font = new Font(Theme.FontFamily, 9.5F),
            Margin = new Padding(4, 0, 0, 4),
        };
        var thanksHead = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            Anchor = AnchorStyles.None,
            BackColor = Theme.Surface,
            Margin = new Padding(0, 14, 0, 2),
        };
        thanksHead.Controls.Add(new Panel
        {
            Size = new Size(DpiForm.DesignPx(thanksNote.PreferredSize.Width) + thanksNote.Margin.Horizontal, 1),
            BackColor = Theme.Surface,
            Margin = Padding.Empty,
        });
        thanksHead.Controls.Add(new Label
        {
            Text = L.T("Special Thanks"),
            AutoSize = true,
            ForeColor = Theme.Accent,
            BackColor = Theme.Surface,
            Font = new Font(Theme.FontFamily, 16F, FontStyle.Bold),
            Margin = Padding.Empty,
        });
        thanksHead.Controls.Add(thanksNote);
        content.Controls.Add(thanksHead);
        content.Controls.Add(Pairs(thankRows));
        Line(copyright, 8.5F, Theme.TextLo, top: 26);

        dialog.Controls.Add(content);
        dialog.FormClosed += (_, _) => { if (_pboBiosRestartPending) Ui(() => RestartApp("--egg-unlocked")); };
        return dialog;
    }

    private const string DouyinUrl = "https://v.douyin.com/6VGnQBTxwIQ/";
    private const string CoDevHandle = "@纯爱出演小猪";
    private const string CoDevDouyinUrl = "https://v.douyin.com/yMpmAidKqdY/";

    private const int QrHeight = 420;

    /// <summary>Sponsor dialog: a short thank-you note above the Alipay and WeChat payment codes.</summary>
    private static DpiForm BuildSponsorDialog()
    {
        const int width = 640;   // fits both codes side by side at QrHeight
        var dlg = NewDialog(L.T("Support the Author"), TitleGlyph.Heart);
        var root = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = Theme.Surface,
            Padding = new Padding(24, 20, 24, 18),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width));

        // Headings are centered; body paragraphs wrap across the full width so the text block fills the dialog.
        Label Para(string text, float size, Color color, bool bold = false, int top = 0, bool body = false) => new()
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(width, 0),
            Anchor = body ? AnchorStyles.Left : AnchorStyles.None,
            TextAlign = body ? ContentAlignment.TopLeft : ContentAlignment.MiddleCenter,
            ForeColor = color,
            BackColor = Theme.Surface,
            Font = new Font(Theme.FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular),
            Margin = new Padding(0, top, 0, 0),
        };

        root.Controls.Add(Para(L.T("Buy the author a coffee"), 18F, Theme.Accent, bold: true));
        root.Controls.Add(Para("Buy Me a Coffee", 9.5F, Theme.TextLo, top: 2));
        root.Controls.Add(Para(
            L.T("AMD Ryzen PBO Studio is an open-source tool I develop on my own in my spare time; every feature is the result of many rounds of refinement. " +
                "If it saved you hours of tuning or got more performance out of your PC, feel free to buy me a coffee!\n" +
                "Every bit of support keeps me maintaining and improving it, and helps more people get a better tuning tool."),
            10F, Theme.TextHi, top: 18, body: true));
        root.Controls.Add(Para(L.T("Support is entirely optional and doesn't unlock anything. Thanks to everyone who uses it!"), 9F, Theme.TextLo, top: 14));

        var codes = Flow(FlowDirection.LeftToRight);
        codes.Anchor = AnchorStyles.None;
        codes.Margin = new Padding(0, 24, 0, 4);
        foreach (string name in new[] { "Alipay", "Wechat" })
        {
            if (LoadQr(name) is not { } img) continue;
            dlg.Disposed += (_, _) => img.Dispose();
            codes.Controls.Add(new PictureBox
            {
                Image = img,
                Size = img.Size,
                Margin = new Padding(10, 0, 10, 0),
            });
        }
        root.Controls.Add(codes);

        dlg.Controls.Add(root);
        // No close button: the title bar closes it, and Esc does too.
        dlg.KeyPreview = true;
        dlg.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) dlg.Close(); };
        return dlg;
    }

    /// <summary>Loads an embedded payment code scaled to QrHeight with smooth resampling, or null if missing.</summary>
    private static Bitmap? LoadQr(string name)
    {
        try
        {
            using var stream = typeof(MainForm).Assembly.GetManifestResourceStream($"RyzenPboStudio.{name}.png");
            if (stream == null) return null;
            using var src = Image.FromStream(stream);
            var bmp = new Bitmap(src.Width * QrHeight / src.Height, QrHeight);
            using var g = Graphics.FromImage(bmp);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.DrawImage(src, new Rectangle(Point.Empty, bmp.Size));
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    // Online updates

    /// <summary>
    /// Checks GitHub Releases and starts downloading a new version in the background. A startup check stays silent until
    /// the update is downloaded and ready to install, and on no update or failure; a manual check prompts at once and
    /// reports every outcome. A forced update found by a silent check installs by itself; <paramref name="forcedOnly"/>
    /// ignores any other update.
    /// </summary>
    private async Task RunUpdateFlowAsync(bool manual, bool forcedOnly = false)
    {
        if (_updateBusy) return;
        if (UpdateBlocked(manual)) return;

        UpdateInfo? info;
        _updateBusy = true;
        _sideRail.UpdateTip = L.T("Checking for updates...");
        try
        {
            IReadOnlyList<ReleaseNote>? currentNotes;
            try
            {
                (info, currentNotes) = await Updater.CheckAsync();
            }
            catch (Exception e)
            {
                if (manual)
                {
                    string error = L.F("Update check failed: {0}", e.Message);
                    if (Updater.LocalNotes() is { } localNotes)
                    {
                        using var failed = BuildUpToDateDialog(localNotes, error);
                        failed.ShowDialog(Form.ActiveForm ?? this);
                    }
                    else
                        ThemedDialog.Show(Form.ActiveForm ?? this, error, L.T("Check for Updates"));
                }
                return;
            }
            if (IsDisposed) return;

            if (info == null)
            {
                _knownNewVersion = null;
                Updater.ClearSkip();
                if (manual)
                {
                    using var latest = BuildUpToDateDialog(Updater.LocalNotes() ?? currentNotes);
                    latest.ShowDialog(Form.ActiveForm ?? this);
                }
                return;
            }

            if (_knownNewVersion != info.Version)
                Log.Write(L.F("New version {0} available (current v{1})", info.Tag, Updater.CurrentVersion));
            _knownNewVersion = info.Version;

            if (!manual && info.Forced)
            {
                _ = ForceUpdateAsync(info);
                return;
            }
            if (forcedOnly) return;

            // Keep a skipped version visible on the update button without downloading or prompting at startup.
            if (!manual && Updater.IsSkipped(info.Version)) return;
        }
        finally
        {
            _updateBusy = false;
            RefreshUpdateTip();
        }

        if (info.NewRuntime != null)
        {
            if (manual || (_promptedVersion != info.Version && !UpdateBlocked(notify: false))) PromptRedownload(info);
            return;
        }

        var prepare = PrepareUpdate(info);
        if (!manual)
        {
            try { await prepare; }
            catch { return; }   // logged by PrepareUpdateAsync; the update button still offers the version
            // A manual check may have prompted for this version meanwhile, or a test started during the download.
            if (IsDisposed || _updateBusy || _promptedVersion == info.Version || UpdateBlocked(notify: false)) return;
        }
        await PromptAndInstallAsync(info, prepare);
    }

    /// <summary>Offers the download page for a release that moved to a newer .NET, which is not installed in place.</summary>
    private void PromptRedownload(UpdateInfo info)
    {
        _updateBusy = true;
        _promptedVersion = info.Version;
        try
        {
            using var prompt = BuildUpdatePrompt(info, ready: false);
            if (prompt.ShowDialog(Form.ActiveForm ?? this) == DialogResult.Yes) OpenUrl($"{Updater.ReleasesPage}/latest");
            else Updater.SkipVersion(info.Version);
        }
        finally
        {
            _updateBusy = false;
        }
    }

    /// <summary>The background download and extraction of <paramref name="info"/>, started once per version; a failed
    /// attempt is started again.</summary>
    private Task<string> PrepareUpdate(UpdateInfo info)
    {
        if (_prepareTask is { IsFaulted: false, IsCanceled: false } && _prepareVersion == info.Version) return _prepareTask;
        _prepareVersion = info.Version;
        return _prepareTask = PrepareUpdateAsync(info);
    }

    /// <summary>Downloads and extracts the update, showing progress on the update button, and in the status bar while
    /// the user waits for it. Returns the extracted root; throws <see cref="UpdateDownloadException"/> when every
    /// source fails.</summary>
    private async Task<string> PrepareUpdateAsync(UpdateInfo info)
    {
        string zipPath;
        try
        {
            int lastPercent = -1;
            string source = "";
            var progress = new Progress<int>(p =>
            {
                if (IsDisposed || p == lastPercent) return;
                lastPercent = p;
                _sideRail.UpdateTip = L.F("Downloading {0}%", p);
                if (_updateWaiting) SetStatus(L.F("Downloading update {0} ({1}) {2}%", info.Tag, source, p), Theme.Warn);
            });
            zipPath = await Updater.DownloadAsync(info, progress,
                s => { source = s; lastPercent = -1; },
                // Show connection and source-switch stages when no byte progress is available.
                stage => Ui(() =>
                {
                    if (IsDisposed) return;
                    _sideRail.UpdateTip = L.T("Downloading...");
                    if (_updateWaiting) SetStatus(L.F("Update {0} · {1}", info.Tag, stage), Theme.Warn);
                }));
        }
        catch (Exception e)
        {
            Log.Write(L.F("Update download failed: {0}", e.Message), "WARN");
            throw new UpdateDownloadException(e);
        }
        finally
        {
            RefreshUpdateTip();
        }

        try
        {
            return await Task.Run(() => Updater.ExtractAndVerify(zipPath));
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to extract or verify the update: {0}", e.Message), "WARN");
            throw;
        }
    }

    private sealed class UpdateDownloadException(Exception inner) : Exception(inner.Message, inner);

    /// <summary>Prompts for <paramref name="info"/>, waits for its download when it is still running, then installs it
    /// and restarts.</summary>
    private async Task PromptAndInstallAsync(UpdateInfo info, Task<string> prepare)
    {
        _updateBusy = true;
        _promptedVersion = info.Version;
        try
        {
            bool update;
            using (var prompt = BuildUpdatePrompt(info, ready: prepare.IsCompletedSuccessfully))
                update = prompt.ShowDialog(Form.ActiveForm ?? this) == DialogResult.Yes;
            if (!update)
            {
                Updater.SkipVersion(info.Version);
                return;
            }
            if (UpdateBlocked(notify: true)) return;

            string newRoot;
            try
            {
                _updateWaiting = true;
                if (!prepare.IsCompleted) SetStatus(L.F("Downloading update {0}...", info.Tag), Theme.Warn);
                newRoot = await prepare;
            }
            catch (UpdateDownloadException)
            {
                SetStatus(L.T("Update download failed"), Theme.Danger);
                using (var dlg = BuildDownloadFailedDialog(info.Tag))
                    dlg.ShowDialog(Form.ActiveForm ?? this);
                return;
            }
            catch (Exception e)
            {
                SetStatus(L.T("Update package verification failed"), Theme.Danger);
                ThemedDialog.Show(Form.ActiveForm ?? this, L.F("The update package can't be used: {0}\n\nThe installed version is unchanged.", e.Message), L.T("Update"));
                return;
            }
            finally
            {
                _updateWaiting = false;
            }
            if (IsDisposed) return;

            // A test, measurement or memory write started during the download keeps the installed version.
            if (UpdateBlocked(notify: true)) return;

            if (await InstallAndCloseAsync(info, newRoot) is { } error)
                ThemedDialog.Show(Form.ActiveForm ?? this, L.F("Cannot install the update: {0}\n\nThe installed version is unchanged.", error), L.T("Update"));
        }
        finally
        {
            _updateBusy = false;
            RefreshUpdateTip();
        }
    }

    /// <summary>Installs the extracted update, starts the new version and closes this one. Returns the error message when
    /// the installation failed.</summary>
    private async Task<string?> InstallAndCloseAsync(UpdateInfo info, string newRoot)
    {
        bool inTray = !Visible;
        SetStatus(L.F("Installing update {0}...", info.Tag), Theme.Warn);
        _installingUpdate = true;
        EnableWindow(Handle, false);   // no test or write may start while files are replaced
        try
        {
            await Task.Run(() => Updater.InstallAndRestart(newRoot, inTray));
        }
        catch (Exception e)
        {
            SetStatus(L.T("Update failed"), Theme.Danger);
            Log.Write(L.F("Failed to install the update: {0}", e.Message), "WARN");
            return e.Message;
        }
        finally
        {
            _installingUpdate = false;
            EnableWindow(Handle, true);
        }

        Log.Write(L.F("Update {0} installed, restarting", info.Tag));
        _skipExitConfirm = true;
        Close();
        return null;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool EnableWindow(IntPtr hwnd, bool enable);

    /// <summary>Looks for a forced update every two hours, so a program left running receives it too.</summary>
    private void InitForcedUpdateTimer()
    {
        _forcedUpdateTimer.Tick += (_, _) =>
        {
            if (AppSettings.Current.AutoCheckUpdate) _ = RunUpdateFlowAsync(manual: false, forcedOnly: true);
        };
        _forcedUpdateTimer.Start();
        FormClosed += (_, _) => _forcedUpdateTimer.Dispose();
    }

    /// <summary>Downloads a forced update, waits until the program has been idle for 15 s, then installs it and restarts
    /// without asking. A failed download is tried again at the next check.</summary>
    private async Task ForceUpdateAsync(UpdateInfo info)
    {
        if (_forcedVersion != null) return;
        _forcedVersion = info.Version;
        try
        {
            await PrepareUpdate(info);
            Log.Write(L.F("Required update {0} is ready and installs when no task is running", info.Tag));
            string newRoot;
            do
            {
                for (int idle = 0; idle < 3; idle = ForcedUpdateBlocked() ? 0 : idle + 1)
                {
                    await Task.Delay(5000);
                    if (IsDisposed) return;
                }
                // The wait can take hours: verify the archive and extract it again rather than trust the files in %TEMP%.
                _prepareTask = null;
                newRoot = await PrepareUpdate(info);
                if (IsDisposed) return;
            }
            while (ForcedUpdateBlocked());

            _updateBusy = true;
            try
            {
                Updater.MarkForced(info.Version);
                await InstallAndCloseAsync(info, newRoot);
            }
            finally
            {
                _updateBusy = false;
                RefreshUpdateTip();
            }
        }
        catch (UpdateDownloadException) { }   // logged by PrepareUpdateAsync
        catch (Exception e)
        {
            Log.Write(L.F("Failed to install the update: {0}", e.Message), "WARN");
        }
        finally
        {
            _forcedVersion = null;
        }
    }

    /// <summary>True while a forced restart would cut off a task, a hardware write or an open dialog, or drop the recovery
    /// state of an interrupted test, which a normal exit clears.</summary>
    private bool ForcedUpdateBlocked() =>
        _updateBusy || _aiClients > 0 || UpdateBlocked(notify: false)
        || _coApplying || _csApplying || _pboApplying || _bootApplying || _limitGuardBusy || !_bootSequenceDone
        || Workspace.WasInterrupted()
        || _tools.Count > 0
        || Application.OpenForms.Cast<Form>().Any(f => f.Modal);

    /// <summary>True while a stress test, a single-core measurement or a BIOS memory write must not be cut short by the
    /// exit an update needs.</summary>
    private bool UpdateBlocked(bool notify)
    {
        if (_testTask is { IsCompleted: false })
        {
            if (notify)
                ThemedDialog.Show(Form.ActiveForm ?? this, L.T("Cannot update while a test is running.\n\nStop the test, let it finish cleaning up, then try again."), L.T("Testing"));
            return true;
        }
        if (Work.Measuring || Work.BiosWriting)
        {
            if (notify)
                ThemedDialog.Show(Form.ActiveForm ?? this, L.T("Cannot update while a measurement or a BIOS write is running.\n\nWait for it to finish, then try again."), L.T("Update"));
            return true;
        }
        return false;
    }

    private const int MaxNotesHeight = 260; // Longer release notes scroll.
    private const int NotesDialogWidth = 480;

    private static TableLayoutPanel NewNotesRoot()
    {
        var root = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = Theme.Surface,
            Padding = new Padding(22, 18, 22, 16),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, NotesDialogWidth));
        return root;
    }

    private static Label NotesPara(string text, float size, Color color, int maxWidth, bool bold = false, Padding? margin = null)
    {
        var m = margin ?? new Padding(0);
        return new Label
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(maxWidth - m.Left, 0),   // indented lines wrap inside the column
            ForeColor = color,
            BackColor = Theme.Surface,
            Font = new Font(Theme.FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular),
            Margin = m,
        };
    }

    /// <summary>Release notes, one bold line per change with a dim explanation, scrolling inside a fixed-height area.</summary>
    private static Control BuildNotesScroller(IReadOnlyList<ReleaseNote> releaseNotes)
    {
        // The notes' width leaves room for the scrollbar.
        int noteWidth = NotesDialogWidth - DpiForm.DesignPx(SystemInformation.VerticalScrollBarWidth) - 4;
        var notes = Flow(FlowDirection.TopDown);
        foreach (var note in releaseNotes)
        {
            if (note.Title.Length > 0)
                notes.Controls.Add(NotesPara("●  " + note.Title, 10.5F, Theme.TextHi, noteWidth, bold: true, margin: new Padding(0, 0, 0, 2)));
            if (note.Detail.Length > 0)
                notes.Controls.Add(NotesPara(note.Detail, 9.5F, Theme.TextLo, noteWidth,
                    margin: new Padding(note.Title.Length > 0 ? 18 : 0, 0, 0, 10)));
        }
        if (releaseNotes.Count == 0)
            notes.Controls.Add(NotesPara(L.T("This update has no release notes."), 9.5F, Theme.TextLo, noteWidth, margin: new Padding(0, 0, 0, 10)));
        var scroller = new Panel
        {
            AutoScroll = true,
            BackColor = Theme.Surface,
            Margin = new Padding(0),
        };
        scroller.HandleCreated += (_, _) => DarkTitleBar.ApplyScrollBars(scroller.Handle);
        scroller.Controls.Add(notes);
        DpiForm.FitHeight(scroller, NotesDialogWidth, notes, 0, max: MaxNotesHeight);
        return scroller;
    }

    /// <summary>Manual check with no newer release, or a failed check (<paramref name="error"/>): the current version,
    /// then its notes when known.</summary>
    private static Form BuildUpToDateDialog(IReadOnlyList<ReleaseNote>? currentNotes, string? error = null)
    {
        const int width = NotesDialogWidth;
        var dlg = NewDialog(L.T("Check for Updates"), error != null ? TitleGlyph.Error : TitleGlyph.Update);
        var root = NewNotesRoot();
        root.Controls.Add(error != null
            ? NotesPara(error, 12F, Theme.Danger, width, bold: true)
            : NotesPara(L.T("You're up to date"), 16F, Theme.Accent, width, bold: true));
        root.Controls.Add(NotesPara($"v{Updater.CurrentVersion}" + (currentNotes != null ? L.T(" · What's new in this version") : ""),
            9F, Theme.TextLo, width, margin: new Padding(0, 4, 0, 0)));
        if (currentNotes != null)
        {
            root.Controls.Add(new Panel { Size = new Size(width, 1), BackColor = Theme.Border, Margin = new Padding(0, 14, 0, 12) });
            root.Controls.Add(BuildNotesScroller(currentNotes));
        }

        var ok = Pill(L.T("OK"), 104, primary: true);
        ok.DialogResult = DialogResult.OK;
        var buttons = Flow(FlowDirection.LeftToRight);
        buttons.Anchor = AnchorStyles.Right;
        buttons.Margin = new Padding(0, 16, 0, 0);
        buttons.Controls.Add(ok);
        root.Controls.Add(buttons);

        dlg.Controls.Add(root);
        dlg.AcceptButton = ok;
        dlg.CancelButton = ok;
        return dlg;
    }

    /// <summary>Update prompt: version headline and download size, the release notes, then a restart note.
    /// <paramref name="ready"/> means the update is already downloaded. Returns DialogResult.Yes to update, or to open the
    /// download page when the release has to be downloaded by hand.</summary>
    private static Form BuildUpdatePrompt(UpdateInfo info, bool ready)
    {
        const int width = NotesDialogWidth;
        var dlg = NewDialog(L.T("New Version"), TitleGlyph.Update);
        var root = NewNotesRoot();

        root.Controls.Add(NotesPara(L.F("{0} is available", info.Tag), 16F, Theme.Accent, width, bold: true));
        double sizeMb = info.Size / 1024.0 / 1024.0;
        root.Controls.Add(NotesPara(info.NewRuntime is { } net ? L.F("Current version v{0} · the new version uses .NET {1}", Updater.CurrentVersion, net)
                                                               : L.F("Current version v{0} · update about {1:F1} MB", Updater.CurrentVersion, sizeMb),
            9F, Theme.TextLo, width, margin: new Padding(0, 4, 0, 0)));
        root.Controls.Add(new Panel { Size = new Size(width, 1), BackColor = Theme.Border, Margin = new Padding(0, 14, 0, 12) });
        root.Controls.Add(BuildNotesScroller(info.Notes));

        root.Controls.Add(NotesPara(info.NewRuntime != null ? L.T("Download this version again, close the program and replace the files in its folder. Settings and logs are kept.")
                                    : ready ? L.T("The update is downloaded; the program restarts to finish installing.")
                                            : L.T("The program closes during the update and restarts when it's installed."),
            8.5F, Theme.TextLo, width, margin: new Padding(0, 6, 0, 0)));

        var ok = Pill(info.NewRuntime != null ? L.T("Open download page") : ready ? L.T("Restart now") : L.T("Update now"), 104, primary: true);
        ok.Width = Math.Max(ok.Width, DpiForm.DesignPx(TextRenderer.MeasureText(ok.Text, ok.Font).Width) + 24);
        var later = Pill(L.T("Later"), 104);
        ok.DialogResult = DialogResult.Yes;
        later.DialogResult = DialogResult.No;
        later.Margin = new Padding(8, 0, 0, 0);
        var buttons = Flow(FlowDirection.LeftToRight);
        buttons.Anchor = AnchorStyles.Right;
        buttons.Margin = new Padding(0, 16, 0, 0);
        buttons.Controls.Add(ok);
        buttons.Controls.Add(later);
        root.Controls.Add(buttons);

        dlg.Controls.Add(root);
        dlg.AcceptButton = ok;
        dlg.CancelButton = later;
        return dlg;
    }

    /// <summary>Shows the available version on the update button, or the check action otherwise.</summary>
    private void RefreshUpdateTip()
    {
        if (IsDisposed) return;
        _sideRail.UpdateTip = _knownNewVersion != null ? L.F("New version v{0}", _knownNewVersion) : L.T("Check for updates");
        _sideRail.UpdateAvailable = _knownNewVersion != null;
    }

    /// <summary>Shown when GitHub and every mirror fail: points users to the QQ group for the latest version.</summary>
    private static Form BuildDownloadFailedDialog(string tag)
    {
        const int width = 400;
        var dlg = NewDialog(L.T("Download Failed"), TitleGlyph.Error);
        var root = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = Theme.Surface,
            Padding = new Padding(22, 18, 22, 16),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width));

        Label Line(string text, float size, Color color, bool bold = false, int bottom = 0, bool center = false) => new()
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(width, 0),
            Anchor = center ? AnchorStyles.None : AnchorStyles.Left,
            ForeColor = color,
            BackColor = Theme.Surface,
            Font = new Font(Theme.FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular),
            Margin = new Padding(0, 0, 0, bottom),
        };

        root.Controls.Add(Line(L.F("Cannot download {0}", tag), 12F, Theme.TextHi, bold: true, bottom: 6));
        root.Controls.Add(Line(L.T("GitHub and every mirror are unreachable; the installed version is unchanged.\nJoin the QQ group to get the latest version:"), 9.5F, Theme.TextLo, bottom: 14));
        root.Controls.Add(Line(L.T("QQ group"), 9F, Theme.TextLo, bottom: 2, center: true));
        root.Controls.Add(Line(Updater.QqGroup, 22F, Theme.Accent, bold: true, bottom: 6, center: true));

        var copyBtn = Pill(L.T("Copy number"), 104, primary: true);
        var closeBtn = Pill(L.T("Close"), 84);
        closeBtn.DialogResult = DialogResult.Cancel;
        closeBtn.Margin = new Padding(8, 0, 0, 0);
        copyBtn.Click += (_, _) =>
        {
            try
            {
                Clipboard.SetText(Updater.QqGroup);
                copyBtn.Text = L.T("Copied");
            }
            catch (Exception ex)
            {
                Log.Write(L.F("Failed to copy the QQ group number: {0}", ex.Message), "WARN");
                copyBtn.Text = L.T("Copy failed");
            }
        };
        var buttons = Flow(FlowDirection.LeftToRight);
        buttons.Anchor = AnchorStyles.Right;
        buttons.Margin = new Padding(0, 14, 0, 0);
        buttons.Controls.Add(copyBtn);
        buttons.Controls.Add(closeBtn);
        root.Controls.Add(buttons);

        dlg.Controls.Add(root);
        dlg.CancelButton = closeBtn;
        return dlg;
    }

    /// <summary>Opens a link in the default browser.</summary>
    private void OpenUrl(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception e)
        {
            ThemedDialog.Show(Form.ActiveForm ?? this, L.F("Cannot open the link: {0}\n\n{1}", e.Message, url), L.T("Notice"));
        }
    }

    /// <summary>Builds a log card for either page; separate textboxes mirror the same log
    /// because one control cannot belong to two parents. <paramref name="withActions"/> adds the PM table, export and clear buttons.</summary>
    private Control BuildLogCard(TextBox box, string titleText, bool withActions)
    {
        var card = NewCard();
        card.Margin = new Padding(0);
        card.Padding = new Padding(14, 10, 14, 12);

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = withActions ? 38 : 32,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Theme.Surface,
            Margin = new Padding(0, 0, 0, 6),
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        header.Controls.Add(new Label
        {
            Text = titleText,
            Dock = DockStyle.Fill,
            ForeColor = Theme.TextHi,
            BackColor = Theme.Surface,
            Font = new Font(Theme.FontFamily, 10F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(0, 0, 0, withActions ? 4 : 0), // Centers the title on the buttons.
        }, 0, 0);

        if (withActions)
        {
            _pmTableBtn = LogActionBtn(L.T("Export PM Table"), PillIcon.Export, OnPmTableExport);
            _pmTableBtn.Normal = Theme.SurfaceAlt;
            _pmTableBtn.Hover = Theme.AccentSoft;
            _pmTableBtn.Outline = Theme.SpinBorder;
            _pmTableBtn.ForeColor = Theme.TextMid;
            _tips.SetToolTip(_pmTableBtn, L.T("Samples the PM table at idle and under load and saves it as CSV"));
            header.Controls.Add(_pmTableBtn, 1, 0);

            var exportBtn = LogActionBtn(L.T("Export full log"), PillIcon.Export, ExportLog);
            exportBtn.Normal = Theme.TelemetrySoft;
            exportBtn.Hover = Color.FromArgb(0x1C, 0x38, 0x52);
            exportBtn.Outline = Color.FromArgb(0x24, 0x4B, 0x6E);
            exportBtn.ForeColor = Theme.Telemetry;
            _tips.SetToolTip(exportBtn, L.T("Exports the full log since the program started"));
            header.Controls.Add(exportBtn, 2, 0);

            // Clearing the display does not remove the session log on disk.
            var clearBtn = LogActionBtn(L.T("Clear log"), PillIcon.Trash, ClearLog);
            clearBtn.Normal = Theme.SurfaceAlt;
            clearBtn.Hover = Theme.AccentSoft;
            clearBtn.Outline = Theme.SpinBorder;
            clearBtn.ForeColor = Theme.TextMid;
            clearBtn.HoverText = Theme.Danger;
            _tips.SetToolTip(clearBtn, L.T("Clears the displayed log; the log file on disk is unaffected"));
            header.Controls.Add(clearBtn, 3, 0);
        }

        box.Multiline = true;
        box.ReadOnly = true;
        box.ScrollBars = ScrollBars.Vertical;
        box.WordWrap = true;
        box.MaxLength = 0;
        box.BorderStyle = BorderStyle.None;
        box.BackColor = Theme.WellBg;
        box.ForeColor = Color.FromArgb(0xD8, 0xDE, 0xE9);
        box.Font = new Font("Consolas", box == _logBoxPbo ? 9.25F : 9.75F);
        box.Dock = DockStyle.Fill;
        box.HandleCreated += (_, _) => DarkTitleBar.ApplyScrollBars(box.Handle);

        var terminal = new Card
        {
            Dock = DockStyle.Fill,
            Fill = Theme.WellBg,
            Stroke = Theme.BorderSubtle,
            Radius = 8,
            BackColor = Theme.Surface,
            Padding = new Padding(10, 8, 6, 8),
            Margin = new Padding(0),
        };
        terminal.Controls.Add(box);

        card.Controls.Add(terminal);
        card.Controls.Add(header);
        return card;
    }

    private static PillButton LogActionBtn(string text, PillIcon icon, Action onClick)
    {
        var b = new PillButton
        {
            Text = text,
            Icon = icon,
            Height = 30,
            Radius = 8,
            Font = new Font(Theme.FontFamily, 9F),
            BackColor = Theme.Surface,
            Margin = new Padding(8, 2, 0, 0),
        };
        // The button grows with the translated text.
        b.Width = Math.Max(96, DpiForm.DesignPx(TextRenderer.MeasureText(text, b.Font).Width) + 44);
        b.Click += (_, _) => onClick();
        return b;
    }

    // Curve Optimizer editor

    /// <summary>Builds the per-core CO editor and its action buttons.</summary>
    private Control BuildCoCard()
    {
        var card = NewCard();
        card.Margin = new Padding(0);
        card.Padding = new Padding(16, 10, 16, 10);

        _coSlotCount = Math.Min(RyzenSmu.SlotCount, CoDisplaySlotCount);

        _coCells.Clear();
        if (!RyzenSmu.HasCoReadback)
        {
            var notice = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Theme.TextMid, Text = CoUnavailable,
            };
            return _coDock = new DetachableCard(card, notice, SectionTitle("Curve Optimizer"), () => _uiScale, _tips)
                { CanDetach = false };
        }
        for (int i = 0; i < CoDisplaySlotCount; i++) _coCells.Add(NewCoCell());

        var bodyTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Surface,
            Padding = new Padding(0, 4, 0, 0),
        };
        bodyTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        // The button column is centered in the space right of the grid (anchored Top only).
        bodyTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bodyTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        bodyTable.Controls.Add(BuildCoGrid(), 0, 0);
        bodyTable.Controls.Add(BuildCoButtonColumn(), 1, 0);

        return _coDock = new DetachableCard(card, bodyTable, SectionTitle("Curve Optimizer"), () => _uiScale, _tips);
    }

    private Control BuildCoGrid()
    {
        var grid = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Theme.Surface,
            ColumnCount = 2,
            Margin = new Padding(0, 0, 6, 0),
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        // The second column has no right margin, so the centered button column sees only visible space.

        grid.Controls.Add(MakeStepButton("+", () => StepRange(0, CoSlotsPerColumn, +1)), 0, 0);
        var ccd1Plus = MakeStepButton("+", () => StepRange(CoSlotsPerColumn, CoDisplaySlotCount, +1));
        ccd1Plus.Enabled = _coSlotCount > CoSlotsPerColumn;
        ccd1Plus.Margin = ccd1Plus.Margin with { Right = 0 };
        grid.Controls.Add(ccd1Plus, 1, 0);

        for (int r = 0; r < CoSlotsPerColumn; r++)
        {
            grid.Controls.Add(MakeCoreCell(r), 0, r + 1);
            grid.Controls.Add(MakeCoreCell(CoSlotsPerColumn + r), 1, r + 1);
        }

        grid.Controls.Add(MakeStepButton("-", () => StepRange(0, CoSlotsPerColumn, -1)), 0, CoSlotsPerColumn + 1);
        var ccd1Minus = MakeStepButton("-", () => StepRange(CoSlotsPerColumn, CoDisplaySlotCount, -1));
        ccd1Minus.Enabled = _coSlotCount > CoSlotsPerColumn;
        ccd1Minus.Margin = ccd1Minus.Margin with { Right = 0 };
        grid.Controls.Add(ccd1Minus, 1, CoSlotsPerColumn + 1);
        return grid;
    }

    private Control MakeCoreCell(int core)
    {
        bool disabled = core >= _coSlotCount || RyzenSmu.IsSlotDisabled(core);
        if (disabled)
            _coCells[core].Enabled = false; // Fused-off or absent slots are fixed at zero.

        var f = new FlowLayoutPanel
        {
            AutoSize = true,
            BackColor = Theme.Surface,
            WrapContents = false,
            Margin = new Padding(0, 0, 12, 0),
        };
        f.Controls.Add(new Label
        {
            Text = $"Core {core}",
            AutoSize = false,
            Width = 56,
            ForeColor = disabled ? Theme.TextLo : Theme.TextHi,
            BackColor = Theme.Surface,
            Font = new Font(Theme.FontFamily, 8.75F),
            Margin = new Padding(0, 6, 4, 0),
        });
        f.Controls.Add(_coCells[core]);
        return f;
    }

    private static NumericUpDown NewCoCell()
    {
        var cell = new NumericUpDown
        {
            Minimum = VoltageAlign.GenerationCoMin(),
            Maximum = Config.CoMax,
            Value = 0,
            Width = 58,
            BackColor = Theme.SurfaceAlt,
            ForeColor = Theme.TextHi,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Center,
            Font = new Font(Theme.FontFamily, 10F),
            Anchor = AnchorStyles.None,   // centered in the row: its height follows the font, not the layout scale
            Margin = new Padding(0, 2, 0, 2),
        };
        cell.ValueChanged += (_, _) => SetCoMinimum(cell, VoltageAlign.GenerationCoMin());
        DarkSpin.Apply(cell);
        return cell;
    }

    private PillButton MakeStepButton(string text, Action onClick)
    {
        var b = Ghost(text);
        b.BackColor = Theme.Surface;
        b.Size = new Size(58, 24);
        b.Radius = 6;
        b.Font = new Font(Theme.FontFamily, 10.5F, FontStyle.Bold);
        b.Margin = new Padding(60, 0, 12, 4);
        b.Click += (_, _) => onClick();
        return b;
    }

    private Control BuildCoButtonColumn()
    {
        var flow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Theme.Surface,
            Anchor = AnchorStyles.Top,
            Margin = new Padding(0, 32, 0, 0),
        };
        PillButton Btn(string text, Action click, string? tip = null)
        {
            var b = Ghost(text);
            b.BackColor = Theme.Surface;
            b.Size = new Size(96, 32);
            b.Radius = 7;
            b.Margin = new Padding(0, 0, 0, 8);
            b.Click += (_, _) => click();
            if (tip != null) _tips.SetToolTip(b, tip);
            return b;
        }
        flow.Controls.Add(Btn(L.T("Apply"), OnCoApply, tip: L.T("Write the current CO settings to the CPU")));
        flow.Controls.Add(Btn(L.T("Refresh"), () => _ = OnCoRefresh(), tip: L.T("Read CO and Fmax from the CPU again")));
        flow.Controls.Add(Btn(L.T("Save"), OnCoSave, tip: L.T("Save the current CO settings to co_profile.json")));
        flow.Controls.Add(Btn(L.T("Load"), OnCoLoad, tip: L.T("Load the saved CO settings (not written to the CPU)")));
        return flow;
    }

    /// <summary>Builds the PBO limit controls and their shared Apply action.</summary>
    private Control BuildParamBar()
    {
        var card = NewCard();
        card.Margin = new Padding(0);
        card.Padding = new Padding(14, 6, 14, 6);

        ConfigNumBox(_fmaxBox, 0, 7000, 25, 74);
        ConfigNumBox(_pptBox, 30, 1000, 5, 62);
        ConfigNumBox(_edcBox, 10, 1000, 5, 62);
        ConfigNumBox(_tdcBox, 10, 1000, 5, 62);

        // Scalar 1X maps to Auto.
        _scalarBox.Width = 70;
        _scalarBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _scalarBox.MaxDropDownItems = 10;
        _scalarBox.FlatStyle = FlatStyle.Flat;
        _scalarBox.BackColor = Theme.SurfaceAlt;
        _scalarBox.ForeColor = Theme.TextHi;
        _scalarBox.Font = new Font(Theme.FontFamily, 10F);
        _scalarBox.Anchor = AnchorStyles.None;
        _scalarBox.Margin = new Padding(0, 0, 6, 0);
        DarkCombo.Apply(_scalarBox, center: true);
        for (int x = 1; x <= 10; x++) _scalarBox.Items.Add($"{x}X");
        _scalarBox.SelectedIndexChanged += (_, _) => { if (!_scalarLoading) _scalarDirty = true; };
        _tips.SetToolTip(_scalarBox,
            L.T("PBO Scalar: 1X is Auto. A higher multiplier lets the SMU use more voltage when boosting.\n" +
                "Written only when changed and Apply is clicked; on 5000 series, writing it also enables PBO."));

        // Anchor None centers the row in the card and each control in the row.
        var flow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Anchor = AnchorStyles.None,
            BackColor = Theme.Surface,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0),
        };
        AddParamPair(flow, "Fmax", _fmaxBox);
        AddParamPair(flow, "PPT (W)", _pptBox);
        AddParamPair(flow, "TDC (A)", _tdcBox);
        AddParamPair(flow, "EDC (A)", _edcBox);
        AddParamPair(flow, "Scalar", _scalarBox);

        var apply = Ghost(L.T("Apply"));
        apply.Size = new Size(84, 30);
        apply.Radius = 7;
        apply.BackColor = Theme.Surface;
        apply.Anchor = AnchorStyles.None;
        apply.Margin = new Padding(12, 0, 0, 0);
        apply.Click += (_, _) => OnPboApply();
        _tips.SetToolTip(apply, L.T("Applies only edited or loaded PBO settings. Unreadable limits stay blank."));
        flow.Controls.Add(apply);

        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 1, BackColor = Theme.Surface };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.Controls.Add(flow, 0, 0);
        return _pboDock = new DetachableCard(card, body, SectionTitle(L.T("PBO Parameters")), () => _uiScale, _tips, row: true);
    }

    private static void ConfigNumBox(PboLimitBox box, int min, int max, int inc, int width)
    {
        box.Minimum = min;
        box.Maximum = max;
        box.Increment = inc;
        box.SetReading(null);
        StyleUpDown(box, width);
        box.Margin = new Padding(0, 0, 8, 0);
        DarkSpin.Apply(box);
    }

    /// <summary>Applies the shared style to a PBO numeric input.</summary>
    private static void StyleUpDown(UpDownBase box, int width)
    {
        box.Width = width;
        box.BackColor = Theme.SurfaceAlt;
        box.ForeColor = Theme.TextHi;
        box.BorderStyle = BorderStyle.FixedSingle;
        box.TextAlign = HorizontalAlignment.Center;
        box.Font = new Font(Theme.FontFamily, 10F);
        box.Anchor = AnchorStyles.None;
        box.Margin = new Padding(0, 7, 8, 3);
    }

    private void SelectScalar(int? scalar)
    {
        _scalarLoading = true;
        _scalarKnown = scalar is >= 1 and <= 10;
        _scalarBox.SelectedIndex = _scalarKnown ? scalar.GetValueOrDefault() - 1 : -1;
        _scalarDirty = false;
        _scalarLoading = false;
    }

    private uint SelectedScalar() => (uint)(_scalarBox.SelectedIndex + 1);

    private static void AddParamPair(FlowLayoutPanel parent, string label, Control box)
    {
        parent.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            ForeColor = Theme.TextLo,
            BackColor = Theme.Surface,
            Font = new Font(Theme.FontFamily, 8.75F),
            Anchor = AnchorStyles.None,
            Margin = new Padding(0, 0, 4, 0),
        });
        parent.Controls.Add(box);
    }

    // Curve Shaper editor

    /// <summary>Builds the 5-by-3 CS grid and its action buttons.</summary>
    private Control BuildCsCard()
    {
        var card = NewCard();
        card.Margin = new Padding(0);
        card.Padding = new Padding(16, 10, 16, 10);

        var bodyTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Surface,
            Padding = new Padding(0, 4, 0, 0),
        };
        bodyTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bodyTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bodyTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bodyTable.Controls.Add(BuildCsGrid(), 0, 0);
        bodyTable.Controls.Add(BuildCsButtonColumn(), 1, 0);

        _csTitleLabel = SectionTitle("Curve Shaper");
        return _csDock = new DetachableCard(card, bodyTable, _csTitleLabel, () => _uiScale, _tips);
    }

    private Control BuildCsButtonColumn()
    {
        var flow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Theme.Surface,
            Margin = new Padding(14, 18, 0, 0),
        };
        PillButton Btn(string text, Action click, string? tip = null)
        {
            var b = Ghost(text);
            b.BackColor = Theme.Surface;
            b.Size = new Size(96, 32);
            b.Radius = 7;
            b.Margin = new Padding(0, 0, 0, 5);
            b.Click += (_, _) => click();
            if (tip != null) _tips.SetToolTip(b, tip);
            return b;
        }
        _csApplyBtn = Btn(L.T("Apply"), OnCsApply, tip: L.T("Write the current Curve Shaper settings to the CPU"));
        _csRefreshBtn = Btn(L.T("Refresh"), () => _ = OnCsRefresh(), tip: L.T("Read Curve Shaper from the CPU again"));
        _csSaveBtn = Btn(L.T("Save"), OnCsSave, tip: L.T("Save the current CS settings to cs_state.json"));
        _csLoadBtn = Btn(L.T("Load"), OnCsLoad, tip: L.T("Load the saved CS settings (not written to the CPU)"));
        flow.Controls.Add(_csApplyBtn);
        flow.Controls.Add(_csRefreshBtn);
        flow.Controls.Add(_csSaveBtn);
        flow.Controls.Add(_csLoadBtn);
        var analyze = Btn(L.Code.StartsWith("zh") ? "曲线分析" : "Analyze", ShowCurveAnalyzer, "Curve Shaper Analyzer");
        analyze.ForeColor = Theme.Accent;
        flow.Controls.Add(analyze);
        return flow;
    }

    private Control BuildCsGrid()
    {
        var grid = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Theme.Surface,
            ColumnCount = 4,
            Margin = new Padding(0),
        };
        for (int i = 0; i < 4; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        grid.Controls.Add(new Label { Text = "", AutoSize = false, Width = CsRowLabelWidth, Height = 18, BackColor = Theme.Surface }, 0, 0);
        string[] cols = { "LOW", "MED", "HIGH" };
        for (int c = 0; c < 3; c++) grid.Controls.Add(CsHeader(cols[c], last: c == 2), c + 1, 0);

        string[] tiers = { "MIN", "LOW", "MED", "HIGH", "MAX" };
        for (int t = 0; t < 5; t++)
        {
            grid.Controls.Add(CsRowLabel(tiers[t]), 0, t + 1);
            for (int c = 0; c < 3; c++)
            {
                _csCells[t, c] = NewCsCell(last: c == 2);
                grid.Controls.Add(_csCells[t, c], c + 1, t + 1);
            }
        }
        return grid;
    }

    /// <summary>Spaces CS temperature columns equally for headers and inputs.</summary>
    private const int CsColumnGap = 10;

    /// <summary>Fits the CS grid and action buttons within the card.</summary>
    private const int CsCellWidth = 48;

    /// <summary>Omits trailing spacing after the last CS column.</summary>
    private static Label CsHeader(string text, bool last) => new()
    {
        Text = text,
        AutoSize = false,
        Width = CsCellWidth,
        Height = 18,
        ForeColor = Theme.TextLo,
        BackColor = Theme.Surface,
        TextAlign = ContentAlignment.MiddleCenter,
        Font = new Font(Theme.FontFamily, 8.25F, FontStyle.Bold),
        Margin = new Padding(0, 0, last ? 0 : CsColumnGap, 2),
    };

    /// <summary>Sets the width shared by CS row labels and the header spacer.</summary>
    private const int CsRowLabelWidth = 50;

    private static Label CsRowLabel(string text) => new()
    {
        Text = text,
        AutoSize = false,
        Width = CsRowLabelWidth,
        Height = 26,
        ForeColor = Theme.TextMid,
        BackColor = Theme.Surface,
        Font = new Font(Theme.FontFamily, 8.5F, FontStyle.Bold),
        TextAlign = ContentAlignment.MiddleRight,
        Margin = new Padding(0, 5, 6, 5),
    };

    private static NumericUpDown NewCsCell(bool last)
    {
        var cell = new NumericUpDown
        {
            Minimum = -50,
            Maximum = 30,
            Value = 0,
            Width = CsCellWidth,
            BackColor = Theme.SurfaceAlt,
            ForeColor = Theme.TextHi,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Center,
            Font = new Font(Theme.FontFamily, 10F),
            Anchor = AnchorStyles.None,
            Margin = new Padding(0, 5, last ? 0 : CsColumnGap, 7),
        };
        DarkSpin.Apply(cell);
        return cell;
    }

    // CO editor behavior

    private void StepRange(int from, int to, int delta)
    {
        for (int i = from; i < to && i < _coCells.Count; i++)
            SetCell(i, Math.Max((int)_coCells[i].Minimum, (int)_coCells[i].Value + delta));
    }

    /// <summary>Sets one core’s CO input without clipping a lower CPU reading.</summary>
    private void SetCell(int i, int v)
    {
        if (i < 0 || i >= _coSlotCount || i >= _coCells.Count || !_coCells[i].Enabled) return;
        SetCoReading(_coCells[i], v);
    }

    // Raising Minimum also changes Value. Keep a lower reading or edit until the cell moves back into range.
    internal static void SetCoMinimum(NumericUpDown cell, int minimum) =>
        cell.Minimum = Math.Min(minimum, cell.Value);

    internal static void SetCoReading(NumericUpDown cell, int value)
    {
        if (value < cell.Minimum) cell.Minimum = value;
        cell.Value = Math.Min(value, cell.Maximum);
    }

    internal static bool LoadCoValues(IReadOnlyList<NumericUpDown> cells, IReadOnlyList<int> offsets, int minimum)
    {
        bool clamped = false;
        for (int i = 0; i < cells.Count && i < offsets.Count; i++)
        {
            var cell = cells[i];
            if (!cell.Enabled) continue;
            cell.Value = Math.Clamp(offsets[i], minimum, (int)cell.Maximum);
            clamped |= offsets[i] < minimum;
        }
        return clamped;
    }

    /// <summary>Reports that the running measurement must finish before tuning values can change.</summary>
    private bool BlockedByMeasurement()
    {
        if (Work.BiosWriting)
        {
            SetStatus(L.T("Settings are being written; wait for it to finish"), Theme.Warn);
            return true;
        }
        if (!Work.Measuring) return false;
        SetStatus(L.T("A measurement is running; apply after it finishes"), Theme.Warn);
        return true;
    }

    private bool _coApplying;
    private bool _changePromptMuted; // The mid-test change prompt stays muted until the app exits.

    private async void OnCoApply()
    {
        if (_coApplying || _bootApplying || !_editorsReady || BlockedByMeasurement()) return;
        _coApplying = true;
        try
        {
            var vals = _coCells.Take(_coSlotCount).Select(c => (int)c.Value).ToList();
            // Manual changes during a test do not take ownership; crash recovery still backs off one step.
            bool testRunning = _testTask is { IsCompleted: false };
            string reason = testRunning ? Journal.ManualInTest : Journal.ManualTakeover;
            var (ok, secs) = await WriteCoAsync(vals, "MANUAL", reason);
            Log.WriteCo(ok ? L.F("Manual CO apply ({0:F1} s):", secs) : L.F("Manual CO apply failed ({0:F1} s):", secs),
                        vals, level: ok ? "INFO" : "ERROR");
            if (IsDisposed) return;
            bool changed = ok && testRunning && _testActive && _testReport?.ConfigurationChanged(vals) == true;
            if (ok && Workspace.WasInterrupted())
            {
                if (testRunning)
                    Log.Write(L.T("Manual CO apply detected: later back-offs start from these values"), "WARN");
                else
                {
                    // Resume the interrupted stage using the user’s offsets without another backoff.
                    Log.Write(L.T("Manual CO apply detected: the test continues with these values"), "WARN");
                    SetStatus(L.T("Interrupted CO taken over · Start continues with it"), Theme.Warn);
                    return;
                }
            }
            SetStatus(ok ? L.T("Curve Optimizer applied") : L.T("CO apply failed"), ok ? Theme.Success : Theme.Danger);

            // The test may have ended while the write ran.
            if (changed && _testTask is { IsCompleted: false }) PromptRestartAfterManualChange("CO", _coDock);
        }
        catch (Exception e)
        {
            Log.Write(L.F("{0} error: {1}", "Curve Optimizer", e.Message), "ERROR");
            if (!IsDisposed) SetStatus(L.T("CO apply failed"), Theme.Danger);
        }
        finally
        {
            _coApplying = false;
        }
    }

    private async Task<(bool ok, double secs)> WriteCoAsync(List<int> vals, string mode, string reason)
    {
        SetStatus(L.T("Writing CO..."), Theme.Warn);
        long started = Environment.TickCount64;
        // Per-core write and readback can take seconds while the SMU is busy under load.
        bool ok = await Task.Run(() => Tuning.Apply(vals, mode, null, reason));
        return (ok, (Environment.TickCount64 - started) / 1000.0);
    }

    /// <summary>After a manual CO or CS change during a test, asks whether to rerun it from the first step and round.
    /// The question opens over the window the change was made in.</summary>
    private void PromptRestartAfterManualChange(string what, DetachableCard? card)
    {
        if (_changePromptMuted) return;
        if (AppSettings.Current.ExpertMode)
        {
            Log.Write(L.F("{0} was changed manually during the test; the test continues", what), "WARN");
            return;
        }
        bool restart = ThemedDialog.Ask(card?.Host ?? this,
            L.F("{0} was changed manually during the test. Restart the test?\nA restart begins at the first round of the first test.", what),
            L.F("{0} changed manually", what), L.T("Restart"), L.T("Continue"),
            L.T("Don't ask again this session, continue"), out _changePromptMuted);
        if (restart && _testTask is { IsCompleted: false } && !_stopRequested)
        {
            _restartReason = what;
            _restartRequested = true;
            _cts?.Cancel();
            _stopBtn.Enabled = false;
            SetStatus(L.T("Restarting the test..."), Theme.Warn);
        }
    }

    private async Task OnCoRefresh()
    {
        try
        {
            int n = _coSlotCount;
            // Off the UI thread: the reads wait for IoLock, which a CO write or the monitor may hold.
            var (off, fmax) = await Task.Run(() => (RyzenSmu.TryReadOffsets(n), RyzenSmu.ReadFmax()));
            if (IsDisposed) return;
            for (int i = 0; i < _coSlotCount && i < off.Count; i++)
                if (off[i] is int value) SetCell(i, value);
            _fmaxBox.SetReading(fmax);
        }
        catch (Exception e)
        {
            Log.Write(L.F("{0} error: {1}", "Curve Optimizer", e.Message), "ERROR");
        }
    }

    private void OnCoSave()
    {
        var profile = new CoProfile { Offsets = _coCells.Take(_coSlotCount).Select(c => (int)c.Value).ToList() };
        if (!profile.Save())
        {
            SetStatus(L.T("Could not save settings, see the log"), Theme.Danger);
            return;
        }
        Log.Write(L.T("CO profile saved to co_profile.json"));
        SetStatus(L.T("CO profile saved"), Theme.Success);
    }

    private void OnCoLoad()
    {
        LoadCoProfile();
        Log.Write(L.T("CO profile loaded (not applied; click Apply to confirm)"));
    }

    private void LoadCoProfile()
    {
        int minimum = VoltageAlign.GenerationCoMin();
        if (LoadCoValues(_coCells, CoProfile.Load().Offsets, minimum))
            Log.Write(L.F("Some saved CO values were raised to the minimum of {0} in the editor.", minimum), "WARN");
    }

    /// <summary>PBO values to write; null leaves one unchanged.</summary>
    internal sealed record PboWrite(uint? Fmax, uint? Ppt, uint? Edc, uint? Tdc, uint? Scalar)
    {
        public bool Empty => Fmax == null && Ppt == null && Edc == null && Tdc == null && Scalar == null;
        public PboValues Values => new((int?)Fmax, (int?)Ppt, (int?)Edc, (int?)Tdc, (int?)Scalar);

        // Rewriting Fmax can replace the board's per-core limits. Require a fresh, different value.
        public PboWrite Changes(PboSnapshot live) => new(
            Fmax is > 0 && live.Fmax is > 0 && live.Fmax != Fmax ? Fmax : null,
            Ppt == live.Ppt ? null : Ppt, Edc == live.Edc ? null : Edc, Tdc == live.Tdc ? null : Tdc, Scalar);
    }

    private void ShowPboReadback(PboResult result)
    {
        void Show(string name, PboLimitBox box)
        {
            if (result.Verification.TryGetValue(name, out var check)) box.SetReading(check.Actual);
        }
        Show("fmax", _fmaxBox);
        Show("ppt", _pptBox);
        Show("edc", _edcBox);
        Show("tdc", _tdcBox);
        if (result.Verification.TryGetValue("scalar", out var scalar)) SelectScalar(scalar.Actual);
    }

    private void ShowPboStatus(PboResult result)
    {
        if (!result.Verified)
        {
            SetStatus(L.T("PBO verification failed, see the log"), Theme.Danger);
            return;
        }
        SetStatus(result.Written ? L.T("PBO limits verified") : L.F("{0} unchanged", "PBO"), Theme.Success);
    }

    private bool _pboApplying;

    private async void OnPboApply()
    {
        if (_pboApplying || _bootApplying || !_editorsReady || BlockedByMeasurement()) return;
        _pboApplying = true;
        try
        {
            var requested = new PboWrite(_fmaxWritable ? _fmaxBox.Change : null,
                _pptBox.Change, _edcBox.Change, _tdcBox.Change, _scalarWritable && _scalarDirty ? SelectedScalar() : null);
            SetStatus(L.T("Writing PBO limits..."), Theme.Warn);
            var before = await Task.Run(() => requested.Scalar == null ? PboControl.ReadLimits() : PboControl.Read());
            if (IsDisposed) return;
            var plan = requested.Changes(before.Snapshot);
            if (plan.Scalar == before.Values.Scalar) plan = plan with { Scalar = null };
            if (requested.Fmax != null && before.Values.Fmax == null)
                Log.Write(L.T("Fmax could not be read, Fmax not written"), "WARN");

            var done = await Task.Run(() => PboControl.Apply(requested.Values, plan.Values, before, L.T("PBO Apply")));
            if (_testActive && done.ChangedFrom(before)) _testReport?.ConfigurationChanged();
            var live = done.Live.Snapshot;
            // A partial apply may change the current test, but must not replace a valid startup profile.
            bool saved = done.CanSave && PboJournal.Record(live, PboJournal.ManualApply);
            if (!done.CanSave && done.WroteLimits) PboJournal.Record(live, PboJournal.ManualReadback);
            if (IsDisposed) return;
            _fmaxBox.Confirm(requested.Fmax, live.Fmax);
            _pptBox.Confirm(requested.Ppt, live.Ppt);
            _edcBox.Confirm(requested.Edc, live.Edc);
            _tdcBox.Confirm(requested.Tdc, live.Tdc);
            if (requested.Scalar != null && SelectedScalar() == requested.Scalar && done.Live.Values.Scalar == requested.Scalar)
                SelectScalar(done.Live.Values.Scalar);
            Log.Write(L.T("Current PBO values: ") + DescribePbo(done.Live), done.Verified ? "INFO" : "WARN");
            if (!saved && done.WroteLimits && done.Verified)
                SetStatus(L.T("Could not save settings, see the log"), Theme.Warn);
            else ShowPboStatus(done);
        }
        catch (Exception e)
        {
            Log.Write(L.F("{0} error: {1}", "PBO", e.Message), "ERROR");
            if (!IsDisposed) SetStatus(L.T("PBO limits partly failed"), Theme.Danger);
        }
        finally
        {
            _pboApplying = false;
        }
    }

    // Curve Shaper behavior

    private bool _csApplying;

    private async void OnCsApply()
    {
        if (_csApplying || _bootApplying || !_editorsReady || BlockedByMeasurement()) return;
        _csApplying = true;
        try
        {
            var g = CsGridFromCells();
            bool testRunning = _testTask is { IsCompleted: false };
            SetStatus(L.T("Writing Curve Shaper..."), Theme.Warn);
            // Off the UI thread: the write waits for IoLock, which a CO write or the monitor may hold.
            var (ok, changed) = await Task.Run(() =>
            {
                var before = testRunning ? ReadCsSnapshot().Margins : null;
                return (RyzenSmu.SetCurveShaper(g), before == null || !before.SequenceEqual(g.Cast<int>()));
            });
            if (ok)
            {
                if (changed && testRunning && _testActive) _testReport?.ConfigurationChanged();
                // Cache applied CS values because older BIOS versions cannot read them back.
                _csState.FromGrid(g);
                _csState.Save();
                // Record what was written so crash recovery restores the latest CS, even when changed mid-test.
                CsJournal.Record(new CsSnapshot { Margins = new List<int>(_csState.Margins) }, CsJournal.ManualApply);
            }
            Log.Write(L.T("Manual Curve Shaper apply") + (_csState.ReadBroken ? L.T(" (fallback mode)") : "") +
                      (ok ? "" : L.T(" (write error, see above)")));
            if (IsDisposed) return;
            SetStatus(ok ? L.T("Curve Shaper applied") : L.T("Curve Shaper apply failed"), ok ? Theme.Success : Theme.Danger);
            // The test may have ended while the write ran.
            if (ok && changed && testRunning && _testTask is { IsCompleted: false }) PromptRestartAfterManualChange("Curve Shaper", _csDock);
        }
        catch (Exception e)
        {
            Log.Write(L.F("{0} error: {1}", "Curve Shaper", e.Message), "ERROR");
            if (!IsDisposed) SetStatus(L.T("Curve Shaper apply failed"), Theme.Danger);
        }
        finally
        {
            _csApplying = false;
        }
    }

    private int[,] CsGridFromCells()
    {
        var g = new int[5, 3];
        for (int t = 0; t < 5; t++)
            for (int c = 0; c < 3; c++)
                g[t, c] = (int)_csCells[t, c].Value;
        return g;
    }

    private async Task OnCsRefresh()
    {
        try
        {
            // Off the UI thread: the read waits for IoLock, which a CO write or the monitor may hold.
            var (g, hasInterface) = await Task.Run(() => (RyzenSmu.ReadCurveShaper(out bool h), h));
            if (IsDisposed) return;

            if (!hasInterface)
            {
                // On older BIOS versions, all-zero readback does not mean the applied CS values were cleared.
                if (!_csState.ReadBroken) { _csState.ReadBroken = true; _csState.Save(); }
                _csTitleLabel.Text = L.T("Curve Shaper (fallback mode)");
                if (!_csState.HasMargins)
                    return; // Keep editor values when no saved CS values exist.
                g = _csState.ToGrid();
            }
            else
            {
                if (_csState.ReadBroken) { _csState.ReadBroken = false; _csState.Save(); }
                _csTitleLabel.Text = "Curve Shaper";
            }

            for (int t = 0; t < 5; t++)
                for (int c = 0; c < 3; c++)
                {
                    var cell = _csCells[t, c];
                    cell.Value = Math.Clamp(g[t, c], (int)cell.Minimum, (int)cell.Maximum);
                }
        }
        catch (Exception e)
        {
            Log.Write(L.F("{0} error: {1}", "Curve Shaper", e.Message), "ERROR");
        }
    }

    /// <summary>Loads saved CS values into the editor without writing hardware.</summary>
    private void OnCsLoad()
    {
        if (!_csState.HasMargins)
        {
            SetStatus(L.T("No CS profile to load"), Theme.Warn);
            return;
        }
        var g = _csState.ToGrid();
        for (int t = 0; t < 5; t++)
            for (int c = 0; c < 3; c++)
            {
                var cell = _csCells[t, c];
                cell.Value = Math.Clamp(g[t, c], (int)cell.Minimum, (int)cell.Maximum);
            }
        Log.Write(L.T("CS profile loaded (not applied; click Apply to confirm)"));
        SetStatus(L.T("CS profile loaded"), Theme.Success);
    }

    /// <summary>Saves editor CS values without writing hardware.</summary>
    private void OnCsSave()
    {
        var profile = new CsState { ReadBroken = _csState.ReadBroken };
        profile.FromGrid(CsGridFromCells());
        if (!profile.Save())
        {
            SetStatus(L.T("Could not save settings, see the log"), Theme.Danger);
            return;
        }
        _csState = profile;
        Log.Write(L.T("CS profile saved to cs_state.json"));
        SetStatus(L.T("CS profile saved"), Theme.Success);
    }

    /// <summary>Enables CS only on supported CPUs and loads the saved CS state; returns whether CS is supported.
    /// Runs before the first await at startup so an unsupported CPU never has CS controls enabled.</summary>
    private bool InitCsEditor()
    {
        bool ok = RyzenSmu.IsCurveShaperSupported();
        foreach (var cell in _csCells) cell.Enabled = ok;
        _csApplyBtn.Enabled = ok;
        _csRefreshBtn.Enabled = ok;
        _csSaveBtn.Enabled = ok;
        _csLoadBtn.Enabled = ok;
        if (_csDock != null) _csDock.CanDetach = ok;
        _csTitleLabel.Text = ok ? "Curve Shaper" : L.T("Curve Shaper (not supported on this CPU)");
        if (ok) _csState = CsState.Load();
        return ok;
    }

    /// <summary>Populates the editor from current CPU values at startup.</summary>
    private async Task InitCoEditorAsync()
    {
        try
        {
            bool cs = InitCsEditor();
            await OnCoRefresh();
            if (_coCells.Count == 0) Log.Write(CoUnavailable, "WARN");
            else if (!IsDisposed && !await Task.Run(RyzenSmu.ProbeCoInterface)) Log.Write(RyzenSmu.InterfaceLockedHint, "WARN");
            if (cs && !IsDisposed) await OnCsRefresh();
            if (!IsDisposed) await InitPboBoxesAsync();
            if (!IsDisposed && _monitorView != null) await _monitorView.ReadCoreRankingAsync();
            if (!IsDisposed && _coCells.Count > 0)
            {
                int minimum = await Task.Run(() => VoltageAlign.DetectCoMin(readBios: true));
                if (!IsDisposed)
                    foreach (var cell in _coCells) SetCoMinimum(cell, minimum);
            }
        }
        finally
        {
            _editorsReady = true;
        }
    }

    // Apply and Start stay blocked until the startup read has filled the editors and the Fmax / Scalar write support,
    // so editor defaults are never written and Zen3 never gets an Fmax write.
    private bool _editorsReady;

    /// <summary>Initializes PPT, EDC, and TDC controls from current CPU limits.</summary>
    private async Task InitPboBoxesAsync()
    {
        try
        {
            // Off the UI thread: the reads wait for IoLock, which the monitor may hold.
            var live = await Task.Run(PboControl.Read);
            if (IsDisposed) return;
            _pptBox.SetReading(live.Values.Ppt);
            _edcBox.SetReading(live.Values.Edc);
            _tdcBox.SetReading(live.Values.Tdc);
            _pptBox.Enabled = live.Status["ppt"] != "unsupported";
            _edcBox.Enabled = live.Status["edc"] != "unsupported";
            _tdcBox.Enabled = live.Status["tdc"] != "unsupported";

            _fmaxWritable = _fmaxBox.Enabled = live.Status["fmax"] != "unsupported";
            if (_fmaxWritable) _fmaxBox.SetReading(live.Values.Fmax);
            else Log.Write($"Fmax · {L.T("unavailable")}");

            SelectScalar(live.Values.Scalar);
            _scalarWritable = _scalarBox.Enabled = live.Status["scalar"] != "unsupported";
            if (!_scalarWritable) Log.Write($"PBO Scalar · {L.T("unavailable")}");
        }
        catch (Exception e)
        {
            // Write support unknown: never send Fmax / Scalar.
            _fmaxWritable = false;
            _scalarWritable = false;
            Log.Write(L.F("{0} error: {1}", "PBO", e.Message), "ERROR");
            if (IsDisposed) return;
            _fmaxBox.Enabled = false;
            _scalarBox.Enabled = false;
        }
    }

    // Control factories

    private static Card NewCard() => new()
    {
        Dock = DockStyle.Fill,
        Padding = new Padding(16, 12, 16, 12),
        Margin = new Padding(0, 0, 0, 10),
    };

    private static Label SectionTitle(string text) => new()
    {
        Text = text,
        UseMnemonic = false,
        Dock = DockStyle.Top,
        Height = 26,
        ForeColor = Theme.TextHi,
        BackColor = Theme.Surface,
        Font = new Font(Theme.FontFamily, 10F, FontStyle.Bold),
        Padding = new Padding(0, 0, 0, 2),
    };

    private static PillButton Primary(string text) => new()
    {
        Text = text,
        Normal = Theme.Accent,
        Hover = Theme.AccentHover,
        ForeColor = Theme.AccentText,
        Font = new Font(Theme.FontFamily, 10F, FontStyle.Bold),
        Size = new Size(140, 38),
        Radius = 8,
        BackColor = Theme.Bg,
        AutoSize = false,
    };

    private static PillButton Ghost(string text) => new()
    {
        Text = text,
        Normal = Theme.SurfaceAlt,
        Hover = Theme.SurfaceHover,
        ForeColor = Theme.TextHi,
        Font = new Font(Theme.FontFamily, 9.5F),
        Size = new Size(130, 38),
        Radius = 8,
        BackColor = Theme.Bg,
        AutoSize = false,
    };

    /// <summary>Selects a mode in the dropdown, falling back to the first item.</summary>
    private void SelectComboFor(string mode)
    {
        int idx = Array.FindIndex(ModeOptions, o => o.mode == mode);
        _modeCombo.SelectedIndex = idx >= 0 ? idx : 0;
    }

    private static void AddFieldPair(FlowLayoutPanel parent, string label, TextBox box, int width)
    {
        var pair = new FlowLayoutPanel
        {
            AutoSize = true,
            BackColor = Theme.Surface,
            WrapContents = false,
            Margin = new Padding(0, 0, 10, 0),
        };
        pair.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            ForeColor = Theme.TextLo,
            BackColor = Theme.Surface,
            Margin = new Padding(0, 6, 4, 0),
        });

        box.BorderStyle = BorderStyle.None;
        box.BackColor = Theme.SurfaceAlt;
        box.ForeColor = Theme.TextHi;
        box.Font = new Font(Theme.FontFamily, 10F);
        box.TextAlign = HorizontalAlignment.Center;
        box.Dock = DockStyle.Fill;

        var field = new Card
        {
            Fill = Theme.SurfaceAlt,
            Stroke = Theme.Border,
            Radius = 7,
            Width = width,
            Height = 28,
            BackColor = Theme.Surface,
            Padding = new Padding(8, 3, 8, 2),
            Margin = new Padding(0),
        };
        field.Controls.Add(box);
        pair.Controls.Add(field);
        parent.Controls.Add(pair);
    }

    internal static Icon? LoadIcon()
    {
        try
        {
            string ico = Path.Combine(Workspace.BaseDir, "ICON.ico");
            if (File.Exists(ico)) return new Icon(ico);

            using var stream = typeof(MainForm).Assembly.GetManifestResourceStream("RyzenPboStudio.ICON.ico");
            return stream != null ? new Icon(stream) : null;
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to load the icon: {0}", e.Message), "WARN");
            return null;
        }
    }

    // Borderless window

    /// <summary>Restores minimize, system-menu, and drop-shadow behavior on the borderless window.
    /// </summary>
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style |= 0x00020000 | 0x00080000;   // WS_MINIMIZEBOX | WS_SYSMENU
            cp.ClassStyle |= 0x00020000;           // CS_DROPSHADOW
            return cp;
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool RedrawWindow(IntPtr hwnd, IntPtr rect, IntPtr region, uint flags);

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    private Size _regionSize;
    private bool _wasMinimized;
    private bool _dwmCorners;   // Windows 11 DWM draws antialiased rounded corners and the border.

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        DarkTitleBar.Apply(Handle);
        _dwmCorners = TryDwmRoundCorners(Handle);
        if (_dwmCorners && Region is { } region)
        {
            Region = null;
            region.Dispose();
        }
    }

    /// <summary>Requests DWM rounded corners with the theme border color; false where unsupported (Windows 10).</summary>
    private static bool TryDwmRoundCorners(IntPtr hwnd)
    {
        try
        {
            int round = 2;   // DWMWCP_ROUND
            if (DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int)) != 0)   // DWMWA_WINDOW_CORNER_PREFERENCE
                return false;
            int border = ColorTranslator.ToWin32(Theme.Border);
            DwmSetWindowAttribute(hwnd, 34, ref border, sizeof(int));   // DWMWA_BORDER_COLOR
            return true;
        }
        catch
        {
            return false;
        }
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_NCPAINT = 0x0085, WM_NCACTIVATE = 0x0086, WM_SIZING = 0x0214, WM_ENTERSIZEMOVE = 0x0231, WM_EXITSIZEMOVE = 0x0232;
        const int WM_SETTINGCHANGE = 0x001A, SPI_SETWORKAREA = 0x002F, WM_POWERBROADCAST = 0x0218;
        if (DpiForm.HandleBlockedClick(this, m, _headerBar, _sideRail?.Brand)) return;
        if (m.Msg == Program.ShowInstanceMessage)
        {
            if (_tray != null && !Visible)
            {
                RevealFromTray();
                return;
            }
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            return;
        }
        if (m.Msg == WM_POWERBROADCAST)
            OnPowerBroadcast((int)m.WParam);
        if (m.Msg == WM_ENTERSIZEMOVE)
            _inSizeMove = true;
        else if (m.Msg == WM_SIZING)
        {
            if (!_resizing)
            {
                // A stretched snapshot follows the drag; the layout is scaled once when it ends.
                _resizing = true;
                SuspendLayout();
                _resizePreview = ResizePreview.Start(this);
            }
            _resizePreview?.Track(ConstrainSizing((int)m.WParam, m.LParam));
            m.Result = (IntPtr)1;
            return;
        }
        else if (m.Msg == WM_EXITSIZEMOVE)
        {
            _inSizeMove = false;
            base.WndProc(ref m);
            if (_resizing)
            {
                _resizing = false;
                FinishResize();
                _resizePreview?.Reveal(Handle);
                _resizePreview = null;
            }
            RescaleIfScreenChanged();
            return;
        }
        if (m.Msg == WM_NCPAINT)
        {
            m.Result = IntPtr.Zero;
            return;
        }
        if (m.Msg == WM_NCACTIVATE && WindowState != FormWindowState.Minimized)
        {
            // Suppress DefWindowProc from drawing classic title-bar/frame chrome when WS_SYSMENU is set on a borderless form.
            m.Result = (IntPtr)1;
            return;
        }
        base.WndProc(ref m);
        if (m.Msg == WM_SETTINGCHANGE && m.WParam == SPI_SETWORKAREA && IsHandleCreated)
            BeginInvoke(RescaleIfScreenChanged);   // the taskbar takes its new size after a DPI change
    }

    /// <summary>Updates the rounded window region after resizing and flushes child paints on restore.</summary>
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (WindowState == FormWindowState.Minimized)
        {
            _wasMinimized = true;
            return;
        }
        bool restored = _wasMinimized;
        _wasMinimized = false;
        if (!_dwmCorners && Width > 0 && Height > 0 && Size != _regionSize)
        {
            _regionSize = Size;
            using var path = Theme.RoundRect(new Rectangle(0, 0, Width, Height), 10);
            var previous = Region;
            Region = new Region(path);
            previous?.Dispose();
        }
        if (restored && IsHandleCreated)
            RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, 0x0080 | 0x0100); // RDW_ALLCHILDREN | RDW_UPDATENOW
    }

    /// <summary>Draws a one-pixel rounded window border where DWM does not.</summary>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_dwmCorners || ClientSize.Width <= 1 || ClientSize.Height <= 1) return;
        using var pen = new Pen(Theme.Border);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var path = Theme.RoundRect(new Rectangle(0, 0, ClientSize.Width - 1, ClientSize.Height - 1), 10);
        e.Graphics.DrawPath(pen, path);
    }

    // Timers

    private void OnLogTimer(object? sender, EventArgs e)
    {
        if (_testActive) _resultsPanel.RefreshTest();
        bool any = false;
        while (_logQueue.TryDequeue(out var line))
        {
            // Mirror log lines into every page-specific textbox.
            _logBox.AppendText(line + "\r\n");
            _logBoxPbo.AppendText(line + "\r\n");
            _resultsPanel.LogBox.AppendText(line + "\r\n");
            any = true;
        }
        if (any)
        {
            _logBox.SelectionStart = _logBox.TextLength;
            _logBoxPbo.SelectionStart = _logBoxPbo.TextLength;
            _resultsPanel.LogBox.SelectionStart = _resultsPanel.LogBox.TextLength;
        }
    }

    // Test control

    private void StartTest(object? sender, EventArgs e)
    {
        // Fmax support is still unknown until the startup reads finish.
        if (!_editorsReady || TaskRunning) return;
        if (!Work.CanStart)
        {
            SetStatus(L.T("Settings are being written; wait for it to finish"), Theme.Warn);
            return;
        }
        if (BlockedByLimitWindow(L.T("Stability Test"))) return;
        _startBtn.Enabled = false;

        if (!TryReadSettings(out int duration, out int singleRounds))
        {
            _startBtn.Enabled = true;
            return;
        }

        // Check for y-cruncher before starting a stress test and show placement instructions if absent.
        try
        {
            YCruncher.FindExe();
        }
        catch (FileNotFoundException ex)
        {
            ThemedDialog.Show(this, ex.Message, L.T("y-cruncher missing"));
            _startBtn.Enabled = true;
            return;
        }

        // Only a Start click asks; resuming an interrupted test was already acknowledged when it first started.
        if (sender == _startBtn && !ConfirmTestRisk())
        {
            _startBtn.Enabled = true;
            return;
        }

        if (!Work.CanStart)
        {
            if (!TaskRunning && !_bootApplying) _startBtn.Enabled = true;
            SetStatus(L.T("Settings are being written; wait for it to finish"), Theme.Warn);
            return;
        }
        if (sender == _startBtn) AutoStart.ResetResumeCount();   // manual start resets the auto-resume streak
        bool restarted = _testReport?.Snapshot().Outcome == TestOutcome.Restarted;
        BeginTest(duration, singleRounds, (_aiPlan ?? _multi).Clone(),
                  Workspace.WasInterrupted() ? "resume" : restarted && sender != _startBtn ? _testReport!.Source : "user");
    }

    /// <summary>Starts the selected test on its own thread once every check has passed.</summary>
    private void BeginTest(int duration, int singleRounds, MultiTestSettings plan, string source)
    {
        var enabledSlots = Enumerable.Range(0, _coSlotCount).Where(i => !RyzenSmu.IsSlotDisabled(i));
        var report = new TestReport(source)
        {
            Layout = _monitorView?.CoreLayout.Where(c => c.Slot < _coSlotCount).ToArray()
                     ?? ResultCore.Layout(enabledSlots, CoSlotsPerColumn, []),
        };
        if (_testReport?.Snapshot() is { Outcome: TestOutcome.Restarted, SupersededBy: null }) _testReport.SetSupersededBy(report.Id);
        _testReport = report;
        RememberReport(report);
        YCruncher.Report = report;
        _resultsPanel.BeginTest(report, report.Layout);
        _aiHandedOver = null;
        _testActive = true;
        HoldMonitor(true);

        _testMode = SelectedMode();
        _durationSeconds = duration;
        _singleRounds = singleRounds; // SEQ and COMBO use their own plan.
        _runPlan = plan;
        _stopRequested = false;
        _cts = new CancellationTokenSource();

        SetControlsEnabled(false);
        _stopBtn.Enabled = true;
        string perRound = _testMode is "SEQ" or "COMBO" ? "" : L.F(" · {0} s per round", duration);
        string scopeText = ScopeLabel(_testScope, _scopeCcd);
        SetStatus(L.F("Running · Mode {0} · Scope {1}{2}", _testMode, scopeText, perRound), Theme.Warn);

        _testTask = Task.Run(RunTestThread);
    }

    private void StopTest(object? sender, EventArgs e)
    {
        _stopRequested = true;
        _restartRequested = false;
        _cts?.Cancel();
        _measureCts?.Cancel();
        _manualRun?.Cancel();
        SetStatus(L.T("Stopping..."), Theme.Warn);
        _stopBtn.Enabled = false;
    }

    private static PboSnapshot ReadPboSnapshot() => PboControl.ReadLimits().Snapshot;

    private static string DescribePbo(PboReading reading)
    {
        var s = reading.Values;
        var parts = new List<string>();
        if (s.Fmax is { } f) parts.Add($"Fmax {f} MHz");
        if (s.Ppt is { } p) parts.Add($"PPT {p} W");
        if (s.Edc is { } e) parts.Add($"EDC {e} A");
        if (s.Tdc is { } t) parts.Add($"TDC {t} A");
        if (s.Scalar is { } x) parts.Add($"Scalar {x}X");
        return parts.Count > 0 ? string.Join(" / ", parts) : L.T("not read");
    }

    /// <summary>Curve Shaper for the log, or null when the CPU has none. An old BIOS cannot read CS back, so the values
    /// recorded by this program stand in.</summary>
    private string? CsLogText()
    {
        if (!RyzenSmu.IsCurveShaperSupported()) return null;
        var grid = RyzenSmu.ReadCurveShaper(out bool readable);
        if (readable) return CsState.LogText(grid, true);
        var state = _csState;
        return state.HasMargins ? CsState.LogText(state.ToGrid(), false) : $"Curve Shaper · {L.T("not read")}";
    }

    private bool RestorePbo(PboSnapshot saved, string context, out bool written,
                            Dictionary<int, (int MaxPerf, int Highest)>? cppc = null, PboSnapshot? beforeSleep = null)
    {
        written = false;
        if (!saved.HasValues)
        {
            Log.Write(L.F("{0}: no PBO record to compare, PBO values not written", context));
            return true;
        }
        var before = PboControl.ReadLimits();
        var (requested, plan) = PboControl.RestorePlan(saved, before, beforeSleep);
        var done = PboControl.Apply(requested, plan, before, context, cppc);
        written = done.Written;
        if (done.Verification.Count == 0)
            Log.Write(L.F("{0}: no PBO changes needed", context));
        else
        {
            Log.Write($"{context} · " + L.T("Current PBO values: ") + DescribePbo(done.Live), done.Verified ? "INFO" : "WARN");
            Ui(() => ShowPboReadback(done));
        }
        return done.Verified;
    }

    /// <summary>Reads the CS margins the CPU runs; null margins when old BIOS cannot read them back.</summary>
    private static CsSnapshot ReadCsSnapshot()
    {
        var g = RyzenSmu.ReadCurveShaper(out bool readable);
        if (!readable) return new CsSnapshot();
        var s = new CsState();
        s.FromGrid(g);
        return new CsSnapshot { Margins = s.Margins };
    }

    /// <summary>
    /// After a crash, restore recorded CS only when the CPU can confirm that its current grid differs.
    /// </summary>
    private void RestoreCsAfterCrash()
    {
        if (!RyzenSmu.IsCurveShaperSupported() || CsJournal.ReadLast() is not { } saved) return;
        if (saved.Margins is not { Count: >= 15 } want)
        {
            Log.Write(L.T("Crash recovery: the last CS record cannot be read back, CS not written"));
            return;
        }
        var restore = CsState.NeedsRestore(want, ReadCsSnapshot().Margins);
        if (restore == null)
        {
            Log.Write(L.T("Cannot verify current Curve Shaper values, CS skipped"), "WARN");
            return;
        }
        if (restore == false)
        {
            Log.Write(L.T("Crash recovery: CS matches the record, not written"));
            return;
        }
        var g = new CsState { Margins = want }.ToGrid();
        bool ok = RyzenSmu.SetCurveShaper(g);
        Log.Write(ok ? L.T("Crash recovery: CS restored from the last record") : L.T("Crash recovery: CS write failed, see above"), ok ? "INFO" : "WARN");
        if (ok)
            Ui(() =>
            {
                for (int t = 0; t < 5; t++)
                    for (int c = 0; c < 3; c++)
                    {
                        var cell = _csCells[t, c];
                        cell.Value = Math.Clamp(g[t, c], (int)cell.Minimum, (int)cell.Maximum);
                    }
            });
    }

    private void RunTestThread()
    {
        _testCompletedNormally = false;
        KeepAwake.Begin();
        try
        {
            _testCompletedNormally = RunTest();
        }
        catch (Exception e)
        {
            Log.Write(L.F("Test error: {0}", e.Message), "ERROR");
        }
        finally
        {
            KeepAwake.End();
            Ui(TestFinished);
        }
    }

    /// <summary>Returns true only after all tests finish; process exit or CO write failure returns false.</summary>
    private bool RunTest()
    {
        // Check the previous crash marker before marking this run active.
        bool interrupted = Workspace.WasInterrupted();
        var prev = Workspace.LoadState();
        var lastEntry = Journal.ReadLastEntry();
        var lastApplied = lastEntry?.Offsets;
        // Resume from manually adopted offsets without an extra backoff.
        bool manualTakeover = lastEntry?.Reason == Journal.ManualTakeover;
        // A resumed AI test stays one, so another crash asks the user again instead of counting down.
        Workspace.MarkInProgress(byAi: AiTestRunning || Workspace.InterruptedByAi());
        OnTestStartedForAutostart();

        int numCores = RyzenSmu.SlotCount;

        string? seqResumePhase = null;
        List<int> offsets;
        int testRound = 0;
        var report = _testReport!;

        if (interrupted && (lastApplied != null || prev != null))
        {
            bool hardReset = Workspace.RecentKernelPowerEvent();
            Log.Write(hardReset
                ? L.T("Last test was interrupted with a kernel power event (likely a crash or power loss), recovering")
                : L.T("Last test did not end normally, recovering"), "WARN");

            // Prefer the last persisted CO record over the state file after a crash.
            offsets = lastApplied is { Count: > 0 }
                ? new List<int>(lastApplied)
                : (prev is { Offsets.Count: > 0 } ? new List<int>(prev.Offsets) : []);

            if (prev != null)
            {
                testRound = prev.TestRound;
                _testMode = string.IsNullOrEmpty(prev.TestMode) ? SelectedMode() : prev.TestMode;
                seqResumePhase = prev.SeqPhase;
                if (!string.IsNullOrEmpty(prev.TestScope)) _testScope = prev.TestScope;
                if (prev.ScopeCcd is int pc) _scopeCcd = pc;
                if (prev.ScopeCores is { Count: > 0 } sc) _customCores = new List<int>(sc);
                if (prev.DurationSeconds is int d) _durationSeconds = d;
                (_autoAdjust, _singleRounds) = prev.ResumeSettings(_autoAdjust, _singleRounds);
                _runPlan = prev.MultiTest is { } plan && plan.IsValid(MultiTestNames) ? plan : LegacyPlan(prev);
            }
            else
            {
                _testMode = SelectedMode(); // Use current UI mode when persisted state is missing.
            }

            var preRecovery = new List<int>(offsets);
            report.BeginCores(preRecovery, prev?.CoreHistory);
            List<int>? recoveryCores = null;
            if (offsets.Count == 0)
            {
                if (_autoAdjust)
                {
                    Log.Write(L.T("Cannot read CO on every active core, test stopped"), "ERROR");
                    return false;
                }
                Log.Write(L.T("Current CO: not read"), "WARN");
            }
            else if (manualTakeover)
            {
                Log.WriteCo(L.T("Keeping the manually applied CO:"), offsets, level: "WARN");
            }
            else
            {
                var enabled = Enumerable.Range(0, offsets.Count).Where(i => !RyzenSmu.IsSlotDisabled(i)).ToList();
                if (enabled.All(i => offsets[i] >= Config.CoMax))
                {
                    Log.Write(L.F("Crash recovery: every core is already at the +{0} CO limit (no room to back off); the cause is most likely not CO, stopping the test", Config.CoMax), "ERROR");
                    report.Fail(TestOutcome.CoLimit);
                    return false;
                }
                foreach (int i in enabled) offsets[i] = Math.Min(Config.CoMax, offsets[i] + Config.StepOnError);
                recoveryCores = enabled;
                Log.WriteCo(L.F("Crash recovery, all cores CO +{0}:", Config.StepOnError), offsets, preRecovery, "WARN");
            }

            // Capture the board's limits before the first recovery write, including CO/CS-only recovery.
            string context = L.T("Crash recovery");
            var cppcBefore = CppcLimit.Snapshot();
            if (!CppcLimit.CompleteSnapshot(cppcBefore))
            {
                Log.Write(context + " · " + L.T("Incomplete CPPC snapshot, recovery stopped"), "ERROR");
                report.Fail(TestOutcome.WriteFailed);
                return false;
            }
            bool restored = true;
            try
            {
                var recoveryAt = DateTime.Now;
                if (offsets.Count > 0 && !Tuning.Apply(offsets, _testMode, seqResumePhase, "crash-recovery", null, out var observed))
                {
                    if (recoveryCores != null)
                        report.AddEvent("crash_recovery", _testMode, [], recoveryCores, preRecovery, offsets, recoveryAt, observed);
                    else report.CoUnavailable();
                    Log.Write(L.T("Crash recovery failed to set CO"), "ERROR");
                    report.Fail(TestOutcome.WriteFailed);
                    return false;
                }
                if (recoveryCores != null)
                    report.AddEvent("crash_recovery", _testMode, [], recoveryCores, preRecovery, offsets, recoveryAt);
                RestoreCsAfterCrash();
                if (PboJournal.ReadLast() is { HasValues: true } savedPbo)
                {
                    restored = RestorePbo(savedPbo, context, out _, cppcBefore);
                    cppcBefore = null; // PboControl already restored and verified this snapshot.
                }
            }
            finally
            {
                if (cppcBefore != null) restored = CppcLimit.RestoreSnapshot(cppcBefore, context);
            }
            if (!restored)
            {
                Log.Write(L.T("PBO verification failed, see the log"), "ERROR");
                report.Fail(TestOutcome.WriteFailed);
                return false;
            }

            if (_testMode == "SEQ" && !string.IsNullOrEmpty(seqResumePhase))
                Log.Write(L.F("Resuming: sequential test from the interrupted {0} stage", seqResumePhase));
            else
                Log.Write(L.F("Resuming: {0} from round {1}", _testMode, testRound));
            Ui(() =>
            {
                SelectMode(_testMode);
                ApplySettingsToUi();
                RestyleScopeButtons();
                RestyleAdjustButtons();
            });
        }
        else
        {
            _testMode = SelectedMode();
            seqResumePhase = null;
            // Start EACH mode at CCD0 unless resuming an interrupted CCD.
            if (_testScope == "EACH") _scopeCcd = 0;
            offsets = RyzenSmu.ReadCompleteOffsets(numCores) ?? [];
            report.BeginCores(offsets);
            if (offsets.Count == 0 && _autoAdjust)
            {
                Log.Write(L.T("Cannot read CO on every active core, test stopped"), "ERROR");
                Workspace.ClearState();
                Workspace.ClearInProgress();
                return false;
            }
            testRound = 0;
            if (offsets.Count > 0) Log.WriteCo(L.T("Current CO:"), offsets);
            else Log.Write(L.T("Current CO: not read"), "WARN");
            var pbo = PboControl.ReadLimits();
            PboJournal.Record(pbo.Snapshot, PboJournal.TestStart);
            if (RyzenSmu.IsCurveShaperSupported()) CsJournal.Record(ReadCsSnapshot(), CsJournal.TestStart);
            Log.Write(L.T("Current PBO values: ") + DescribePbo(pbo));

            // Persist baseline offsets for recovery before the first test callback.
            Journal.Record(offsets, _testMode, null, offsets.Count > 0 ? "baseline" : Journal.UnreadBaseline);
        }

        Log.Write(L.T("Test conditions: ") + (_autoAdjust ? L.F("Auto mode CO step: +{0}", Config.StepOnError) : L.T("Manual"))
                  + (CppcLimit.ActiveSummary() is { } limit ? $" / {L.T("Per-Core Limit")} {limit}" : ""));
        if (CsLogText() is { } startCs) Log.Write(startCs);

        // The Pi benchmark always runs on all cores
        if (_testMode == YCruncher.BenchMode && _testScope != "ALL")
        {
            {
                string ignored = ScopeLabel(_testScope, _scopeCcd);
                Log.Write(L.F("YC018 always uses all cores; the selected scope ({0}) is ignored", ignored), "WARN");
            }
            _testScope = "ALL";
            Ui(RestyleScopeButtons);
        }

        var token = _cts!.Token;

        // EACH mode repeats the full test suite on each CCD.
        // Resume at the CCD saved before interruption.
        bool eachCcd = _testScope == "EACH" && CoreTopology.CcdCount > 1;
        int scopeStart = eachCcd ? Math.Clamp(_scopeCcd, 0, CoreTopology.CcdCount - 1) : 0;
        int scopeEnd = eachCcd ? CoreTopology.CcdCount - 1 : 0;

        // Rough y-cruncher run time of the remaining plan, without back-off reruns; YC018's time depends on the CPU.
        int? estimatedSeconds = null;
        if (_testMode != YCruncher.BenchMode)
        {
            int seqStart = Math.Max(0, _runPlan.Sequence.FindIndex(p => p.Test == seqResumePhase));
            long PassSeconds(bool first) => _testMode switch
            {
                "SEQ" => _runPlan.Sequence.Skip(first ? seqStart : 0).Sum(p => (long)p.Seconds * p.Rounds),
                "COMBO" => (long)_runPlan.ComboSeconds * _runPlan.ComboRounds * _runPlan.ComboTests.Count,
                _ => (long)_durationSeconds * _singleRounds,
            };
            long seconds = PassSeconds(true) + PassSeconds(false) * (scopeEnd - scopeStart);
            Log.Write(L.F("Estimated {0} minutes; failing cores add more time", (seconds + 59) / 60));
            estimatedSeconds = (int)Math.Min(seconds, int.MaxValue);
        }
        report.SetPlan(_testMode, _testScope == "CCD" ? $"CCD{_scopeCcd}" : _testScope,
                       _testScope == "CUSTOM" ? new List<int>(_customCores) : null, estimatedSeconds);

        bool allPassed = true;
        for (int pass = scopeStart; pass <= scopeEnd; pass++)
        {
            if (_stopRequested || _restartRequested) break;
            if (eachCcd) _scopeCcd = pass;
            int ccd = eachCcd ? pass : _scopeCcd;
            var (scopeLogical, scopeCores) = ResolveScope(eachCcd ? "CCD" : _testScope, ccd);
            if (_testScope != "ALL" && (scopeLogical is not { Count: > 0 } || scopeCores is not { Count: > 0 }))
            {
                Log.Write(L.T("Cannot determine the selected scope, test stopped"), "ERROR");
                allPassed = false;
                break;
            }
            string scopeLabel = ScopeLabel(eachCcd ? "CCD" : _testScope, ccd);

            bool passOk = RunOnePass(scopeLogical, scopeCores, scopeLabel);
            seqResumePhase = null;
            if (!passOk) // Do not advance CCD after an incomplete pass.
            {
                allPassed = false;
                break;
            }
            if (pass < scopeEnd)
            {
                Log.Write(L.F(">>> CCD{0} test done, cleaning up...", pass));
                YCruncher.Kill();
            }
        }

        void SavePass(string? phase = null) => Workspace.SaveState(new TestState
        {
            Offsets = offsets,
            TestRound = testRound,
            TestMode = _testMode,
            SeqPhase = phase,
            TestScope = _testScope,
            ScopeCcd = _scopeCcd,
            ScopeCores = _testScope == "CUSTOM" ? new List<int>(_customCores) : null,
            DurationSeconds = _durationSeconds,
            SingleRounds = _singleRounds,
            AutoAdjust = _autoAdjust,
            CoreHistory = report.CoreSnapshot().History,
            MultiTest = _testMode is "SEQ" or "COMBO" ? _runPlan : null,
            Timestamp = DateTimeOffset.Now.ToUnixTimeSeconds(),
        });

        bool RunOnePass(List<int>? scopeLogical, List<int>? scopeCores, string scopeLabel)
        {
            bool passOk = true;
            if (_testMode == "SEQ")
            {
                // Step names are unique within a plan, so the name identifies the step to resume.
                var phases = _runPlan.Sequence;

                int startIdx = 0;
                if (!string.IsNullOrEmpty(seqResumePhase))
                {
                    for (int i = 0; i < phases.Count; i++)
                        if (phases[i].Test == seqResumePhase) { startIdx = i; break; }
                }

                for (int pi = startIdx; pi < phases.Count; pi++)
                {
                    if (_stopRequested || _restartRequested) break;
                    string name = phases[pi].Test;
                    int iters = phases[pi].Rounds;

                    Log.Write(L.F("\n>>> Starting {0} ({1} rounds)", name, iters));
                    SavePass(name);

                    bool ok;
                    (ok, offsets) = YCruncher.RunStressTest(new[] { AlgoOf(name) }, iters, offsets, phases[pi].Seconds, _testMode, token, _autoAdjust, NotifyManualError, scopeLogical, scopeCores, scopeLabel);
                    if (!ok)
                    {
                        Log.Write(L.F("{0} not completed", name), "WARN");
                        passOk = false;
                        break;
                    }
                    testRound = 0;

                    if (pi < phases.Count - 1)
                    {
                        Log.Write(L.F(">>> {0} done, cleaning up...", name));
                        YCruncher.Kill();
                    }
                }
            }
            else if (_testMode == "COMBO")
            {
                {
                    string comboNames = string.Join("+", _runPlan.ComboTests);
                    Log.Write(L.F("\n>>> Starting combined test {0} ({1} rounds)", comboNames, _runPlan.ComboRounds));
                }
                SavePass();

                bool ok;
                var comboAlgos = _runPlan.ComboTests.Select(AlgoOf).ToArray();
                (ok, offsets) = YCruncher.RunStressTest(comboAlgos, _runPlan.ComboRounds, offsets, _runPlan.ComboSeconds, _testMode, token, _autoAdjust, NotifyManualError, scopeLogical, scopeCores, scopeLabel);
                if (ok) Log.Write(L.T("Combined test complete!"));
                else passOk = false;
            }
            else
            {
                var (algo, iters) = GetTestConfig(_testMode);
                SavePass();

                bool ok;
                (ok, offsets) = _testMode == YCruncher.BenchMode
                    ? YCruncher.RunPiBench(iters, offsets, _testMode, token, _autoAdjust, NotifyManualError)
                    : YCruncher.RunStressTest(new[] { algo }, iters, offsets, _durationSeconds, _testMode, token, _autoAdjust, NotifyManualError, scopeLogical, scopeCores, scopeLabel);
                if (ok) Log.Write(L.T("All tests complete!"));
                else passOk = false;
            }
            return passOk;
        }

        // Include CO applied manually during the test, which the stress loop only reads back on backoff.
        if (offsets.Count > 0 && YCruncher.RefreshBaselineFromCpu(offsets, log: false)) report.SetCo(offsets);
        else
        {
            if (offsets.Count == 0) report.CoUnavailable();
            offsets.Clear();
            Log.Write(L.T("Current CO: not read"), "WARN");
        }

        if (_restartRequested)
        {
            Log.WriteCo(_restartReason == "Curve Shaper" ? L.T("Curve Shaper changed manually, restarting the test. Current CO:")
                                                         : L.T("CO changed manually, restarting the test:"), offsets, level: "WARN");
            Workspace.ClearState();
            Workspace.ClearInProgress();
            return false;
        }

        // An incomplete run must not produce final results unless the user stopped it.
        if (!allPassed && !_stopRequested)
        {
            if (YCruncher.LaunchFailed && !AiTestRunning)
                Ui(() =>
                {
                    using var dlg = new CardDialog(L.T("y-cruncher failed to start"), icon: TitleGlyph.Error);
                    dlg.AddCard(CardDialog.Tone.Risk, L.T("y-cruncher cannot start properly"),
                        pill: L.F("Crashed {0} times in a row", YCruncher.MaxSilentExits),
                        body: L.T("Check that the Visual C++ runtime is fully installed! The test stopped and CO was not changed."));
                    dlg.AddCard(CardDialog.Tone.Warn, L.T("Steps to fix"), steps: new[]
                    {
                        L.T("Install or repair the Visual C++ runtime (x64)"),
                        L.T("Start the test again"),
                    });
                    dlg.ShowDialog(this);
                });
            Log.WriteCo(L.T("Test not completed, no final result. Current CO:"), offsets, level: "WARN");
            Workspace.ClearState();
            Workspace.ClearInProgress(); // Clear the marker to avoid a false backoff next run.
            return false;
        }

        // A stopped run has not passed: no pass summary and no final result.
        if (_stopRequested)
        {
            Workspace.ClearState();
            Workspace.ClearInProgress();
            return true;
        }

        Log.Write("\n" + new string('=', 50));
        if (offsets.Count > 0) Log.WriteCo(L.T("Passing PBO values:"), offsets);
        if (CsLogText() is { } cs) Log.Write(cs);

        try
        {
            var sb = new StringBuilder();
            sb.AppendLine(L.T("Finished: ") + $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine(L.T("Mode: ") + _testMode);
            sb.AppendLine(L.T("Scope: ") + ScopeLabel(_testScope, _scopeCcd));
            sb.AppendLine();
            sb.AppendLine(_testMode switch
            {
                "SEQ" => L.T("Tests: sequential ") +
                         string.Join(" → ", _runPlan.Sequence.Select(st => L.F("{0} {1} rounds × {2} s", st.Test, st.Rounds, st.Seconds))),
                "COMBO" => L.T("Tests: combined ") + string.Join("+", _runPlan.ComboTests) +
                           L.F(", {0} rounds, {1} s per test per round", _runPlan.ComboRounds, _runPlan.ComboSeconds),
                _ => L.F("Time per round: {0} s", _durationSeconds) + Environment.NewLine +
                     L.F("Rounds: {0}", _singleRounds),
            });
            sb.AppendLine();
            if (offsets.Count == 0) sb.AppendLine(L.T("Current CO: not read"));
            for (int i = 0; i < offsets.Count; i++)
                sb.AppendLine(L.F("Physical core {0}: {1}", i, offsets[i]));
            File.WriteAllText(Workspace.FinalOffsets, sb.ToString(), Encoding.UTF8);
            Log.Write(L.T("Final result saved to ") + Workspace.FinalOffsets);
        }
        catch (Exception e)
        {
            Log.Write(L.F("Failed to save the result: {0}", e.Message), "WARN");
        }

        Workspace.ClearState();
        Workspace.ClearInProgress(); // Normal completion clears the marker.

        return true;
    }

    private void TestFinished()
    {
        SetStatus(L.T("Cleaning up processes..."), Theme.Warn);
        YCruncher.Kill();

        _testActive = false;
        _testReport!.Finish(_restartRequested ? TestOutcome.Restarted
                            : _stopRequested ? TestOutcome.Stopped
                            : _testCompletedNormally ? TestOutcome.Passed : null);
        _coverage.Finish(_testReport.CoverageStage());
        _resultsPanel.EndTest();
        SetControlsEnabled(true);
        _stopBtn.Enabled = false;
        if (_restartRequested)
        {
            _restartRequested = false;
            StartTest(null, EventArgs.Empty);
            if (!_testActive)
            {
                HoldMonitor(false);
                EndAiTest();
            }
            return;
        }
        HoldMonitor(false);
        EndAiTest();
        SetStatus(L.T("Ready"), Theme.Success);
        OnTestFinishedForAutostart();

        // An AI test has nobody to close a dialog, which would block the next request.
        if ((AppSettings.Current.ExpertMode || AiTestRunning) && !_stopRequested)
        {
            bool ok = _testCompletedNormally;
            Log.Write(ok ? L.T("Test complete!") : L.T("Test Not Completed"), ok ? "INFO" : "WARN");
            SetStatus(ok ? L.T("Test complete!") : L.T("Test Not Completed"), ok ? Theme.Success : Theme.Warn);
        }
        else if (_testCompletedNormally && !_stopRequested)
            ThemedDialog.Show(this, L.T("Test complete!"), L.T("Done"));
        else if (!_stopRequested)
            ThemedDialog.Show(this, L.T("The test did not finish and produced no final result; see the run log."), L.T("Test Not Completed"));
        else
            Log.Write(L.T("Test stopped and processes cleaned up"));
    }

    // Single Core Boost and voltage alignment

    private PillButton _scbBtn = null!;
    private PillButton _alignBtn = null!;
    private CancellationTokenSource? _measureCts;
    private Task? _measureTask;
    private MeasureReport? _measureReport;
    private readonly ResultsPanel _resultsPanel = new() { Dock = DockStyle.Fill };

    private void InitMeasureButtons()
    {
        // Width follows the translated text so longer languages are not clipped.
        PillButton MeasureBtn(string text, int minWidth)
        {
            var font = new Font(Theme.FontFamily, 8.75F, FontStyle.Bold);
            return new PillButton
            {
                Text = text,
                Size = new Size(Math.Max(minWidth, DpiForm.DesignPx(TextRenderer.MeasureText(text, font).Width) + 24), 30),
                Radius = 7,
                Font = font,
                BackColor = Theme.Surface,
                Normal = Theme.AccentSoft,
                Hover = Theme.AccentSoftHover,
                Outline = Theme.Accent,
                ForeColor = Theme.TextHi,
            };
        }
        _scbBtn = MeasureBtn(L.T("Single Core Boost"), 88);
        _alignBtn = MeasureBtn(L.T("Voltage Align"), 88);
        _alignBtn.Enabled = _coCells.Count > 0;
        _scbBtn.Margin = new Padding(0, 0, 8, 0);
        _alignBtn.Margin = new Padding(0);
        _tips.SetToolTip(_scbBtn, L.T("Runs a single-core load on each core and measures its frequency / effective frequency / voltage at the current CO"));
        _tips.SetToolTip(_alignBtn, L.T("Measures each core at the starting CO. On each CCD, the gold or silver core with the lower voltage at a common frequency is the reference.\nAligns voltages and probes the gold and silver cores first to find the frequency plateau. Uses CPPC if hardware rankings are unavailable.\nRetests all cores, fine-tunes slower cores and realigns voltages. Backs off cores with errors and stops lowering their CO."));
        _scbBtn.Click += (_, _) => StartSingleCoreBoost("user");
        _alignBtn.Click += (_, _) => OnAlignClick();
    }

    private bool StartSingleCoreBoost(string source)
    {
        var report = new MeasureReport(source, "measure") { Align = _resultsPanel.LastReference };
        if (!StartMeasure(L.T("Single Core Boost"), (win, ct) => SingleCoreBoost.Run(_monitorView, win, report.AddRow, ct), report.Finish))
            return false;
        _measureReport = report;
        RememberReport(report);
        return true;
    }

    private void OnAlignClick()
    {
        if (BlockedByLimitWindow(L.T("Voltage Alignment"))) return;
        if (VoltageAlign.Confirm(this, _monitorView, out int startCo)) StartVoltageAlign("user", startCo);
    }

    private bool StartVoltageAlign(string source, int startCo)
    {
        if (_coCells.Count == 0) return false;
        var report = new MeasureReport(source, "align");
        int editorMin = (int)_coCells[0].Minimum;
        if (!StartMeasure(L.T("Voltage Alignment"), (win, ct) =>
            {
                var final = VoltageAlign.Run(_monitorView, editorMin, startCo, win, report, ct);
                if (final == null) return false;
                report.SetCo(final);
                Ui(() => { for (int i = 0; i < _coSlotCount && i < final.Count; i++) SetCell(i, final[i]); });
                return true;
            }, report.Finish))
            return false;
        _measureReport = report;
        RememberReport(report);
        return true;
    }

    /// <summary>Runs a single-core measurement in the background, results shown on the TESTING page. Mutually exclusive
    /// with stress tests; the stop button cancels it. The offset poll timer is paused so it does not wake cores.</summary>
    private bool StartMeasure(string title, Func<ResultsPanel, CancellationToken, bool> work, Action<MeasureOutcome>? finished = null)
    {
        if (TaskRunning || !_editorsReady) return false;
        if (!Work.CanStart)
        {
            SetStatus(L.T("Settings are being written; wait for it to finish"), Theme.Warn);
            return false;
        }
        if (BlockedByLimitWindow(title)) return false;
        if (!SingleCoreBoost.IsSupported)
        {
            ThemedDialog.Show(this, L.T("The CPU does not support AVX2 / FMA, so the single-core load cannot run."), title);
            return false;
        }

        var cts = new CancellationTokenSource();
        _measureCts = cts;
        var win = _resultsPanel;
        win.Begin();

        SetControlsEnabled(false);
        _stopBtn.Enabled = true;
        SetStatus(L.F("{0} running", title), Theme.Warn);
        HoldMonitor(true);

        _measureTask = Task.Run(() =>
        {
            bool ok = false;
            KeepAwake.Begin();
            try { ok = work(win, cts.Token); }
            catch (Exception e) { Log.Write(L.F("{0} error: {1}", title, e.Message), "ERROR"); }
            finally
            {
                KeepAwake.End();
                bool cancelled = cts.IsCancellationRequested;
                if (cancelled) Log.Write(L.F("{0} cancelled", title), "WARN");
                win.Finish(cancelled ? L.T("Cancelled") : ok ? L.T("Done") : L.T("Failed, see the run log"), ok && !cancelled);
                finished?.Invoke(cancelled ? MeasureOutcome.Stopped : ok ? MeasureOutcome.Done : MeasureOutcome.Failed);
                Ui(() =>
                {
                    HoldMonitor(false);
                    SetControlsEnabled(true);
                    _stopBtn.Enabled = false;
                    SetStatus(L.T("Ready"), Theme.Success);
                });
            }
        });
        return true;
    }

    private void SetStatus(string text, Color color)
    {
        _headerBar.SetStatus(text, color);
        _coDock?.SetStatus(text, color);
        _csDock?.SetStatus(text, color);
        _pboDock?.SetStatus(text, color);
    }

    private (string algo, int iters) GetTestConfig(string mode)
    {
        string algo = Array.Find(ModeOptions, o => o.mode == mode).algo;
        if (string.IsNullOrEmpty(algo)) algo = "VSTv3";
        return (algo, _singleRounds);
    }

    private bool TryReadSettings(out int duration, out int singleRounds)
    {
        duration = 0;
        singleRounds = 0;
        try
        {
            duration = ReadPositiveInt(_durationBox.Text, L.T("Time per round"));
            singleRounds = ReadPositiveInt(_roundsBox.Text, L.T("Rounds"));
            return true;
        }
        catch (Exception ex)
        {
            ThemedDialog.Show(this, ex.Message, L.T("Invalid Value"));
            return false;
        }
    }

    private static int ReadPositiveInt(string raw, string label)
    {
        if (!int.TryParse(raw.Trim(), out int v))
            throw new InvalidOperationException(L.F("{0} must be a positive integer", label));
        if (v <= 0)
            throw new InvalidOperationException(L.F("{0} must be greater than 0", label));
        return v;
    }

    private void ApplySettingsToUi()
    {
        _durationBox.Text = _durationSeconds.ToString();
        _roundsBox.Text = _singleRounds.ToString();
    }

    /// <summary>Returns the selected logical and physical cores; all-core scope returns
    /// (null, null) to use the unrestricted y-cruncher command.</summary>
    private (List<int>? logical, List<int>? physical) ResolveScope(string scope, int ccd)
    {
        switch (scope)
        {
            case "CCD":
            {
                var logical = CoreTopology.LogicalCoresOfCcd(ccd);
                if (logical.Count == 0) return (null, null);
                var slots = CoreTopology.PhysicalCoresOfCcd(ccd)
                    .Select(RyzenSmu.OsCoreToSlot).OrderBy(x => x).ToList();
                return (logical, slots);
            }
            case "CUSTOM":
            {
                if (_customCores.Count == 0) return (null, null);
                // Convert selected SMU slots to OS core IDs before resolving logical cores.
                var osCores = _customCores.Select(RyzenSmu.SlotToOsCore).Where(c => c >= 0).ToList();
                var logical = CoreTopology.LogicalCoresOfPhysical(osCores);
                if (logical.Count == 0) return (null, null);
                return (logical, new List<int>(_customCores));
            }
            default:
                return (null, null);
        }
    }

    private string ScopeLabel(string scope, int ccd) => scope switch
    {
        "CCD" => $"CCD{ccd}",
        "CUSTOM" => L.T("Custom cores ") + $"[{string.Join(", ", _customCores)}]",
        "EACH" => L.T("Each CCD in turn"),
        _ => L.T("All cores"),
    };

    private string SelectedMode() => _selectedMode;

    private void SelectMode(string mode)
    {
        _selectedMode = mode;
        if (Array.Exists(ModeOptions, o => o.mode == mode)) SelectComboFor(mode);
        RestyleModeButtons();
    }

    private void SetControlsEnabled(bool enabled)
    {
        _startBtn.Enabled = enabled;
        _modeCombo.Enabled = enabled;
        _durationBox.Enabled = enabled;
        _roundsBox.Enabled = enabled;
        if (_seqBtn != null) _seqBtn.Enabled = enabled;
        if (_comboBtn != null) _comboBtn.Enabled = enabled;
        if (_multiSetBtn != null) _multiSetBtn.Enabled = enabled;
        if (_stepSetBtn != null) _stepSetBtn.Enabled = enabled;
        if (_autoAdjBtn != null) _autoAdjBtn.Enabled = enabled;
        if (_manualAdjBtn != null) _manualAdjBtn.Enabled = enabled;
        foreach (var b in _scopeBtns) b.Enabled = enabled;
        if (_scbBtn != null) _scbBtn.Enabled = enabled;
        if (_alignBtn != null) _alignBtn.Enabled = enabled && _coCells.Count > 0;
    }

    private void ClearLog()
    {
        while (_logQueue.TryDequeue(out _)) { }
        _logBox.Clear();
        _logBoxPbo.Clear();
        _resultsPanel.LogBox.Clear();
    }

    /// <summary>Machine and current settings above the exported log. Reads the hardware, so call it off the UI thread.</summary>
    private string ExportHeader()
    {
        var sb = new StringBuilder();
        // One failed reading must not stop the export.
        void Line(string label, Func<string?> read)
        {
            string? text = null;
            try { text = read(); } catch { }
            if (string.IsNullOrWhiteSpace(text)) text = L.T("not read");
            sb.AppendLine(label + (text.StartsWith('\n') ? ":" : ": ") + text);
        }

        sb.AppendLine(Log.Section($"AMD Ryzen PBO Studio {HeaderBar.DisplayVersion} · {DateTime.Now:yyyy-MM-dd HH:mm:ss}"));
        Line("CPU", SystemInfo.GetCpuName);
        Line("SMU", () =>
        {
            var cpu = RyzenSmu.SharedCpu;
            uint v = cpu.smu.Version;
            int active = Enumerable.Range(0, RyzenSmu.SlotCount).Count(i => !RyzenSmu.IsSlotDisabled(i));
            return $"{(v >> 16) & 0xFF}.{(v >> 8) & 0xFF}.{v & 0xFF} · PM Table 0x{cpu.smu.TableVersion:X6} · " +
                   $"{cpu.info.codeName} Stepping {cpu.info.stepping} · {cpu.info.topology.ccds} CCD / {active} PHY CORES";
        });
        Line(L.T("Motherboard"), SystemInfo.GetMotherboard);
        Line("BIOS", () => $"{SystemInfo.GetBiosVersion()} · AGESA {SystemInfo.GetAgesaVersion()}");
        Line(L.T("Memory"), () =>
        {
            var speeds = ZenStates.Core.SystemInfo.SMBios.MemoryDevices
                .Where(d => d.Size > 0 && d.ConfiguredSpeed > 0).Select(d => $"{d.ConfiguredSpeed} MT/s").Distinct();
            return $"{SystemInfo.GetMemoryVendor()} {SystemInfo.GetInstalledMemory()} {string.Join(" / ", speeds)}".Trim();
        });
        Line("OS", SystemInfo.GetOsVersion);

        sb.AppendLine().AppendLine(Log.Section(L.T("Settings at export")));
        Line("CO", () => RyzenSmu.ReadCompleteOffsets(RyzenSmu.SlotCount) is { Count: > 0 } co
            ? "\n  " + string.Join("\n  ", Log.CoRows(co)) : null);
        Line("PBO", () => DescribePbo(PboControl.ReadLimits()));
        Line(L.T("Per-Core Limit"), () => CppcLimit.ActiveSummary() ?? L.T("unavailable"));
        try { if (CsLogText() is { } cs) sb.AppendLine(cs.Replace("\n", "\n  ")); } catch { }
        return sb.AppendLine().ToString().ReplaceLineEndings();
    }

    /// <summary>Saves the machine info, the current settings and the full log, including entries cleared from the display.</summary>
    private async void ExportLog()
    {
        using var dlg = new SaveFileDialog
        {
            Title = L.T("Export full log"),
            Filter = "Text Files (*.txt)|*.txt",
            FileName = $"RyzenPboStudio_Log_{DateTime.Now:yyyyMMdd_HHmmss}.txt",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            string path = dlg.FileName, displayed = _logBox.Text;
            await Task.Run(() => Log.Export(path, displayed, ExportHeader()));
            Log.Write(L.F("Run log exported: {0}", Path.GetFileName(path)));
        }
        catch (Exception e)
        {
            if (IsDisposed) return;
            ThemedDialog.Show(this, L.F("Cannot export the log: {0}", e.Message), L.T("Export full log"));
        }
    }

    private PillButton _pmTableBtn = null!;
    private bool _pmTableExporting;

    /// <summary>Exports the PM table in the background; clicking again stops it. It runs as the measurement task, so
    /// stress tests, BIOS writes, updates and exit already wait for it or cancel it.</summary>
    private void OnPmTableExport()
    {
        if (_pmTableExporting)
        {
            _pmTableBtn.Enabled = false;
            StopTest(this, EventArgs.Empty);
            return;
        }

        string title = L.T("Export PM Table");
        if (!Work.CanStart)
        {
            ThemedDialog.Show(this, L.T("Cannot export the PM table while a test, measurement or write is running."), title);
            return;
        }
        if (BlockedByLimitWindow(title)) return;
        if (!ThemedDialog.Ask(this, L.T("Takes about 35 seconds and loads the CPU briefly. Close other programs first."),
                title, title, L.T("Cancel")) || !Work.CanStart)
            return;

        var cts = new CancellationTokenSource();
        _measureCts = cts;
        var report = new MeasureReport("user", "pm_table");
        _measureReport = report;
        _pmTableExporting = true;
        _pmTableBtn.Text = L.T("Stop");
        SetControlsEnabled(false);
        _stopBtn.Enabled = true;
        SetStatus(L.F("{0} running", title), Theme.Warn);

        _measureTask = Task.Run(() =>
        {
            string? path = null;
            try
            {
                path = PmTableExport.Run(_monitorView, cts.Token);
                Log.Write(L.F("PM table exported: {0}", Path.GetFileName(path)));
            }
            catch (OperationCanceledException) { Log.Write(L.F("{0} cancelled", title), "WARN"); }
            catch (Exception e) { Log.Write(L.F("{0} error: {1}", title, e.Message), "ERROR"); }
            finally
            {
                report.Finish(path != null ? MeasureOutcome.Done : cts.IsCancellationRequested ? MeasureOutcome.Stopped : MeasureOutcome.Failed);
                Ui(() =>
                {
                    _pmTableExporting = false;
                    _pmTableBtn.Text = title;
                    _pmTableBtn.Enabled = true;
                    SetControlsEnabled(true);
                    _stopBtn.Enabled = false;
                    SetStatus(L.T("Ready"), Theme.Success);
                    if (path == null) return;
                    try { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\""); } catch { }
                });
            }
        });
    }

    /// <summary>Dispatches an action to the UI thread when the window is available.</summary>
    private void Ui(Action action)
    {
        try
        {
            if (IsHandleCreated && !IsDisposed)
                BeginInvoke(action);
        }
        catch
        {
        }
    }

    private async Task CloseAfterManualRunAsync()
    {
        while (_manualRun != null) await Task.Delay(100);
        if (!IsDisposed) Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_installingUpdate && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            return;
        }
        if (HideToTrayOnClose(e)) return;

        // Only user-initiated close is a normal exit; preserve recovery state on shutdown or termination.
        bool userClosing = e.CloseReason is CloseReason.UserClosing or CloseReason.ApplicationExitCall;

        // A BIOS write is never cut off by a user close.
        if (userClosing && ((_memOcPage?.IsWriting ?? false) || _pboBiosWriting))
        {
            ThemedDialog.Show(this, L.T("Settings are being written to the BIOS. Exit after the write finishes."), L.T("Confirm"));
            e.Cancel = true;
            return;
        }

        // A single-core measurement or voltage alignment may be writing CO: stop it first, then exit once it has ended.
        if (userClosing && _measureTask is { IsCompleted: false } measure)
        {
            e.Cancel = true;
            if (!ThemedDialog.Ask(this, L.T("A measurement is running. Stop it and exit?"), L.T("Confirm"), L.T("Exit"), L.T("Cancel")))
                return;
            _measureCts?.Cancel();
            SetStatus(L.T("Stopping..."), Theme.Danger);
            _ = measure.ContinueWith(_ => Ui(Close), TaskScheduler.Default);
            return;
        }

        // An HTFmax load or a limit calibration in its own window restores the limits before the exit.
        if (userClosing && _manualRun is { } run)
        {
            e.Cancel = true;
            if (!ThemedDialog.Ask(this, L.T("A measurement is running. Stop it and exit?"), L.T("Confirm"), L.T("Exit"), L.T("Cancel")))
                return;
            if (_manualRun == run) run.Cancel();
            SetStatus(L.T("Stopping..."), Theme.Danger);
            _ = CloseAfterManualRunAsync();
            return;
        }

        if (_testTask is { IsCompleted: false })
        {
            // Do not block system shutdown with a confirmation dialog.
            if (userClosing)
            {
                if (!ThemedDialog.Ask(this, L.T("A test is running. Exit anyway?"), L.T("Confirm"), L.T("Exit"), L.T("Cancel")))
                {
                    e.Cancel = true;
                    return;
                }
            }
            _stopRequested = true;
            _cts?.Cancel();
        }
        else if (userClosing && !ConfirmExit())
        {
            e.Cancel = true;
            return;
        }

        _measureCts?.Cancel();

        // Clear the crash marker only on user close; otherwise resume and back off CO at next launch.
        if (userClosing)
            Workspace.ClearInProgress();
        OnClosingForAutostart(userClosing);
        YCruncher.Kill();
        if (!_startHidden) SaveWindowPlacement();   // a window never shown has no placement of its own
        base.OnFormClosing(e);
    }
}
