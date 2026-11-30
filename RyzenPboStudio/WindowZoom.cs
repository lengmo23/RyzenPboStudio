using System.Diagnostics;
using System.Runtime.InteropServices;

namespace RyzenPboStudio;

/// <summary>
/// Screen-switch transition on its own thread, so it keeps animating while the main window is rescaled. An overlay
/// zooms from the old bounds to the new ones showing two DWM thumbnails, scaled on the GPU: a snapshot of the window
/// as it was, cross-faded into the live (cloaked) window once it has been rescaled.
/// </summary>
internal sealed class WindowZoom : Form
{
    private const int ZoomMs = 280, BlendMs = 180, TimeoutMs = 4000;
    private const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOPMOST = 0x8;
    private const int DWMWA_CLOAK = 13, DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2;
    private const int DWM_TNP_RECTDESTINATION = 0x1, DWM_TNP_OPACITY = 0x4, DWM_TNP_VISIBLE = 0x8, DWM_TNP_SOURCECLIENTAREAONLY = 0x10;
    private const uint SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct DWM_THUMBNAIL_PROPERTIES
    {
        public int dwFlags;
        public RECT rcDestination;
        public RECT rcSource;
        public byte opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool fVisible;
        [MarshalAs(UnmanagedType.Bool)] public bool fSourceClientAreaOnly;
    }

    [DllImport("dwmapi.dll")] private static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
    [DllImport("dwmapi.dll")] private static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi.dll")] private static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DWM_THUMBNAIL_PROPERTIES props);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    /// <summary>Cloaked window holding the snapshot, as the source of the first thumbnail.</summary>
    private sealed class SnapshotHost : Form
    {
        public SnapshotHost(Bitmap snapshot, Rectangle bounds)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            BackgroundImage = snapshot;
            BackgroundImageLayout = ImageLayout.None;
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1;
            DwmSetWindowAttribute(Handle, DWMWA_CLOAK, ref on, sizeof(int));   // never visible itself
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            e.Cancel = true;   // keeps the snapshot's pixel size
            base.OnDpiChanged(e);
        }
    }

    private readonly Rectangle _from;
    private readonly ManualResetEventSlim _shown = new();
    private readonly TaskCompletionSource _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly object _sync = new();
    private Rectangle _to;
    private bool _arrived;           // the main window has been rescaled; fade its thumbnail in
    private volatile bool _finish;   // the main window is uncloaked; close the overlay
    private IntPtr _oldThumb, _newThumb;

    private WindowZoom(Rectangle from, Rectangle to)
    {
        (_from, _to) = (from, to);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Bounds = from;
        BackColor = Theme.Bg;
    }

    /// <summary>Completes when the zoom and the cross-fade have ended; the overlay then shows exactly the window.</summary>
    public Task Done => _done.Task;

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // Topmost rather than owned: it lives on another thread and must stay above the cloaked main window.
            cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = DWMWCP_ROUND;
        DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        e.Cancel = true;   // the animation sets every frame's bounds itself
        base.OnDpiChanged(e);
    }

    /// <summary>Captures the screen over <paramref name="from"/> and starts zooming it towards <paramref name="to"/> on a
    /// new thread; returns once the snapshot covers the window, or null when the overlay could not be shown.</summary>
    public static WindowZoom? Start(IntPtr window, Rectangle from, Rectangle to)
    {
        Bitmap snapshot;
        try
        {
            snapshot = new Bitmap(from.Width, from.Height);
            using var g = Graphics.FromImage(snapshot);
            g.CopyFromScreen(from.Location, Point.Empty, from.Size);
        }
        catch { return null; }

        var zoom = new WindowZoom(from, to);
        var thread = new Thread(() => zoom.Run(window, snapshot)) { IsBackground = true, Name = "WindowZoom" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (zoom._shown.Wait(1000)) return zoom;
        zoom._finish = true;
        return null;
    }

    /// <summary>Main thread: the window has been rescaled and painted at <paramref name="bounds"/>.</summary>
    public void Arrive(Rectangle bounds)
    {
        lock (_sync)
        {
            _to = bounds;
            _arrived = true;
        }
    }

    /// <summary>Main thread, after uncloaking the window: closes the overlay once that composition is on screen.</summary>
    public void Finish() => _finish = true;

    /// <summary>Animation thread: one frame per DWM composition until the main thread finishes or the timeout passes.</summary>
    private void Run(IntPtr window, Bitmap snapshot)
    {
        SnapshotHost? host = null;
        try
        {
            host = new SnapshotHost(snapshot, _from);
            host.Show();
            host.Update();
            Show();
            if (DwmRegisterThumbnail(Handle, host.Handle, out _oldThumb) != 0 ||
                DwmRegisterThumbnail(Handle, window, out _newThumb) != 0)
                return;
            Frame(_from, 0, false);
            DwmFlush();
            _shown.Set();

            var clock = Stopwatch.StartNew();
            long blendStart = -1;
            while (!_finish && clock.ElapsedMilliseconds < TimeoutMs)
            {
                Rectangle to;
                bool arrived;
                lock (_sync) { to = _to; arrived = _arrived; }

                long ms = clock.ElapsedMilliseconds;
                double t = Math.Min(1.0, ms / (double)ZoomMs);
                double e = 1 - Math.Pow(1 - t, 3);
                var rect = new Rectangle(
                    Lerp(_from.X, to.X, e), Lerp(_from.Y, to.Y, e),
                    Lerp(_from.Width, to.Width, e), Lerp(_from.Height, to.Height, e));

                double blend = 0;
                if (arrived)
                {
                    if (blendStart < 0) blendStart = ms;
                    blend = Math.Min(1.0, (ms - blendStart) / (double)BlendMs);
                }
                Frame(rect, blend, arrived);
                if (t >= 1 && blend >= 1) _done.TrySetResult();

                DwmFlush();
                Application.DoEvents();
            }
            DwmFlush();   // the composition with the uncloaked window
        }
        catch { }
        finally
        {
            _shown.Set();
            _done.TrySetResult();
            if (_newThumb != IntPtr.Zero) DwmUnregisterThumbnail(_newThumb);
            if (_oldThumb != IntPtr.Zero) DwmUnregisterThumbnail(_oldThumb);
            Close();
            host?.Close();
            snapshot.Dispose();

        }
    }

    private static int Lerp(int a, int b, double t) => (int)Math.Round(a + (b - a) * t);

    private void Frame(Rectangle rect, double blend, bool showNew)
    {
        SetWindowPos(Handle, IntPtr.Zero, rect.X, rect.Y, rect.Width, rect.Height, SWP_NOZORDER | SWP_NOACTIVATE);
        var dest = new RECT { Right = rect.Width, Bottom = rect.Height };
        var props = new DWM_THUMBNAIL_PROPERTIES
        {
            dwFlags = DWM_TNP_RECTDESTINATION | DWM_TNP_OPACITY | DWM_TNP_VISIBLE | DWM_TNP_SOURCECLIENTAREAONLY,
            rcDestination = dest,
            opacity = 255,
            fVisible = blend < 1,
        };
        DwmUpdateThumbnailProperties(_oldThumb, ref props);
        props.opacity = (byte)Math.Round(255 * blend);
        props.fVisible = showNew;
        DwmUpdateThumbnailProperties(_newThumb, ref props);
    }
}
