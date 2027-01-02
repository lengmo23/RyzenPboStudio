using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace RyzenPboStudio;

/// <summary>Tray: with "Close to tray" the tray icon stays for the session and closing the window hides it, Exit in
/// the tray menu quits; with "Hide the window at startup" a logon autostart stays in the tray until opened. While the
/// program runs, a saved Per-Core Limit that Windows replaced is written again.</summary>
internal sealed partial class MainForm
{
    private bool _startHidden;             // window not shown yet; opened from the tray
    private bool _startupStarted;
    private bool _updateCheckPending;      // the startup update check waits until the window is opened
    private NotifyIcon? _tray;             // while started hidden or Close to tray is on
    private bool _exitRequested;           // Exit from the tray menu: closing quits instead of hiding
    private bool _trayHintShown;
    private readonly List<string> _bootReport = new();   // boot-apply results for the tray balloon
    private bool _bootReportError;
    private readonly System.Windows.Forms.Timer _limitGuardTimer = new() { Interval = 5000 };
    private bool _limitGuardBusy;
    private bool _monitorHeld;             // a test or measurement needs the monitor while the window is hidden

    /// <summary>While hidden, showing the form only creates its handle and starts the startup steps.</summary>
    protected override void SetVisibleCore(bool value)
    {
        if (value && _startHidden)
        {
            if (!IsHandleCreated)
            {
                CreateHandle();
                BeginInvoke(new Action(() => _ = RunStartupOnceAsync()));
            }
            value = false;
        }
        base.SetVisibleCore(value);
        SyncMonitorPolling();
        if (value && IsHandleCreated) BeginInvoke(RescaleIfScreenChanged);   // the screen may have changed while hidden
    }

    /// <summary>Keep polling in the tray for tests, measurements, HTFmax and manual coverage capture.</summary>
    private void SyncMonitorPolling() => _monitorView?.SetPolling(Visible || _monitorHeld || _recordExternal || _tools.ContainsKey("htf"));

    private void HoldMonitor(bool hold)
    {
        _monitorHeld = hold;
        SyncMonitorPolling();
    }

    /// <summary>Runs from Shown, or right after the handle exists when started hidden.</summary>
    private async Task RunStartupOnceAsync()
    {
        if (_startupStarted) return;
        _startupStarted = true;
        await RunStartupAsync();
    }

    /// <summary>Shows the tray icon while the window is still hidden at startup or Close to tray is on.</summary>
    private void SyncTray()
    {
        bool want = _startHidden || AppSettings.Current.CloseToTray;
        if (want && _tray == null) InitTray();
        else if (!want && _tray != null) DisposeTray();
    }

    private void InitTray()
    {
        var menu = new DarkMenu();
        menu.AddItem(L.T("Open main window"), (_, _) => RevealFromTray(), bold: true);
        menu.Items.Add(new ToolStripSeparator());
        menu.AddItem(L.T("Exit"), (_, _) => ExitFromTray());
        _tray = new NotifyIcon
        {
            Icon = Icon ?? SystemIcons.Application,
            Text = "AMD Ryzen PBO Studio",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _tray.DoubleClick += (_, _) => RevealFromTray();
    }

    private void DisposeTray()
    {
        if (_tray == null) return;
        var menu = _tray.ContextMenuStrip;
        _tray.Visible = false;
        _tray.Dispose();
        menu?.Dispose();
        _tray = null;
    }

    /// <summary>Shows the window from the tray (the first show also runs Load and Shown).</summary>
    private void RevealFromTray()
    {
        _startHidden = false;
        SyncTray();
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        if (_updateCheckPending)
        {
            _updateCheckPending = false;
            _ = RunUpdateFlowAsync(manual: false);
        }
    }

    /// <summary>Called first in OnFormClosing: with Close to tray a user close hides the window. Exit from the tray,
    /// restart and update still quit.</summary>
    private bool HideToTrayOnClose(FormClosingEventArgs e)
    {
        if (!AppSettings.Current.CloseToTray || _tray == null || _exitRequested || _skipExitConfirm
            || e.CloseReason != CloseReason.UserClosing)
            return false;
        e.Cancel = true;
        Hide();
        if (TaskRunning)
            _tray.ShowBalloonTip(8000, "AMD Ryzen PBO Studio", L.T("A test is running; keeping the main window open is recommended"), ToolTipIcon.Warning);
        else if (!_trayHintShown)
        {
            _trayHintShown = true;
            _tray.ShowBalloonTip(5000, "AMD Ryzen PBO Studio", L.T("Still running in the tray; right-click the tray icon to exit"), ToolTipIcon.Info);
        }
        return true;
    }

    /// <summary>Quits through the normal exit path. A running task, a BIOS write or "Confirm before exit" asks
    /// first, so the window is shown for that question.</summary>
    private void ExitFromTray()
    {
        bool asks = _testTask is { IsCompleted: false } || _measureTask is { IsCompleted: false } || _manualRun != null || (_memOcPage?.IsWriting ?? false) || _pboBiosWriting
                    || AppSettings.Current.ConfirmExit;
        if (asks && !Visible) RevealFromTray();
        _exitRequested = true;
        Close();
        // Cancelled: the next close hides to the tray again. A stopping measurement closes later by itself.
        if (!IsDisposed && _measureTask is not { IsCompleted: false } && _manualRun == null) _exitRequested = false;
    }

    /// <summary>Status of a boot-apply step, also collected for the tray balloon.</summary>
    private void BootStatus(string text, Color color)
    {
        SetStatus(text, color);
        _bootReport.Add(text);
        if (color == Theme.Danger) _bootReportError = true;
    }

    private void ShowBootReport()
    {
        if (_tray == null || _bootReport.Count == 0) return;
        _tray.ShowBalloonTip(8000, "AMD Ryzen PBO Studio", string.Join("\n", _bootReport),
                             _bootReportError ? ToolTipIcon.Warning : ToolTipIcon.Info);
    }

    /// <summary>Refresh saved limits even when automatic reapplication is off.</summary>
    private void InitLimitGuard()
    {
        _limitGuardTimer.Tick += async (_, _) =>
        {
            if (_limitGuardBusy || CppcLimit.GuardPaused || !CppcLimit.HasProfiles) return;
            if (_autostartLaunch && !_bootSequenceDone) return;   // the startup sequence writes the limit after PBO
            _limitGuardBusy = true;
            try
            {
                if (AutoStart.LimitApplyEnabled) await Task.Run(CppcLimit.ReapplyIfChanged);
                if (!IsDisposed && !CppcLimit.GuardPaused) _monitorView?.RefreshFreqLimits();
            }
            catch (Exception e) { Log.Write(L.F("Frequency limit error: {0}", e.Message), "ERROR"); }
            finally { _limitGuardBusy = false; }
        };
        _limitGuardTimer.Start();
        FormClosed += (_, _) => _limitGuardTimer.Dispose();
    }
}

/// <summary>Dark context menu painted by its own renderer instead of the native menu look; Windows 11 rounds its
/// corners and draws the border in the theme colour.</summary>
internal sealed class DarkMenu : ContextMenuStrip
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public DarkMenu()
    {
        Renderer = new DarkMenuRenderer();
        ShowImageMargin = false;
        ShowCheckMargin = false;
        BackColor = Theme.Surface;
        ForeColor = Theme.TextHi;
        Font = new Font(Theme.FontFamily, 9.5F);
        Padding = new Padding(4);
    }

    public void AddItem(string text, EventHandler click, bool bold = false)
    {
        var item = new ToolStripMenuItem(text, null, click)
        {
            ForeColor = Theme.TextHi,
            Padding = new Padding(4, 6, 36, 6),   // width comes from the items, so the hover row spans the menu
        };
        if (bold) item.Font = new Font(Font, FontStyle.Bold);
        Items.Add(item);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            int round = 3;   // DWMWCP_ROUNDSMALL, Windows 11 only
            DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));   // DWMWA_WINDOW_CORNER_PREFERENCE
            int border = ColorTranslator.ToWin32(Theme.Border);
            DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int));  // DWMWA_BORDER_COLOR
        }
        catch { /* Square corners are acceptable. */ }
    }

    private sealed class DarkMenuRenderer : ToolStripRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using var b = new SolidBrush(Theme.Surface);
            e.Graphics.FillRectangle(b, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = e.ToolStrip?.DeviceDpi / 96f ?? 1f;
            using var path = Theme.RoundRect(new Rectangle(0, 0, e.Item.Width - 1, e.Item.Height - 1), Theme.Px(5, s));
            using var b = new SolidBrush(Theme.SurfaceHover);
            g.FillPath(b, path);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.TextHi : Theme.TextLo;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawLine(pen, 6, y, e.Item.Width - 6, y);
        }
    }
}
