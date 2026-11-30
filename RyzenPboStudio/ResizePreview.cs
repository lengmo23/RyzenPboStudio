using System.Runtime.InteropServices;

namespace RyzenPboStudio;

/// <summary>
/// Border-drag preview: an owned overlay that covers the main window and shows a snapshot of it stretched on the GPU
/// (a DWM thumbnail), so the drag stays smooth while the window's layout waits. When the drag ends and the window has
/// been laid out at its new size, the live window is faded in over the snapshot and the overlay closes.
/// </summary>
internal sealed class ResizePreview : Form
{
    private const int FadeMs = 150;
    private const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TRANSPARENT = 0x20;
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

    /// <summary>Cloaked window holding the snapshot, as the thumbnail source.</summary>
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

    private readonly Bitmap _snapshot;
    private readonly SnapshotHost _host;
    private IntPtr _thumb;
    private Size _size;

    private ResizePreview(Bitmap snapshot, Rectangle bounds)
    {
        _snapshot = snapshot;
        _host = new SnapshotHost(snapshot, bounds);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Bounds = bounds;
        BackColor = Theme.Bg;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT;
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
        e.Cancel = true;   // Track sets the bounds itself
        base.OnDpiChanged(e);
    }

    /// <summary>Snapshots <paramref name="owner"/> and covers it with the preview; null when that is not possible.</summary>
    public static ResizePreview? Start(Form owner)
    {
        var bounds = owner.Bounds;
        Bitmap snapshot;
        try
        {
            snapshot = new Bitmap(bounds.Width, bounds.Height);
            using var g = Graphics.FromImage(snapshot);
            g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
        }
        catch { return null; }

        var preview = new ResizePreview(snapshot, bounds);
        try
        {
            preview._host.Show();
            preview._host.Update();
            preview.Show(owner);
            if (DwmRegisterThumbnail(preview.Handle, preview._host.Handle, out var thumb) == 0)
            {
                preview._thumb = thumb;
                preview.Track(bounds);
                DwmFlush();
                return preview;
            }
        }
        catch { }
        preview.Dispose();
        preview._host.Dispose();
        snapshot.Dispose();
        return null;
    }

    /// <summary>Moves the preview to <paramref name="bounds"/> with the snapshot stretched to fill it.</summary>
    public void Track(Rectangle bounds)
    {
        SetWindowPos(Handle, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height, SWP_NOZORDER | SWP_NOACTIVATE);
        _size = bounds.Size;
        SetThumbnail(_thumb, 255);
    }

    /// <summary>Fades <paramref name="window"/>, laid out at the preview's bounds, in over the snapshot and closes.</summary>
    public void Reveal(IntPtr window)
    {
        try
        {
            if (DwmRegisterThumbnail(Handle, window, out var live) == 0)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                double t;
                do
                {
                    t = Math.Min(1.0, clock.ElapsedMilliseconds / (double)FadeMs);
                    SetThumbnail(live, (byte)Math.Round(255 * t));
                    DwmFlush();
                } while (t < 1);
                DwmUnregisterThumbnail(live);
            }
        }
        finally
        {
            Close();
        }
    }

    private void SetThumbnail(IntPtr thumb, byte opacity)
    {
        var props = new DWM_THUMBNAIL_PROPERTIES
        {
            dwFlags = DWM_TNP_RECTDESTINATION | DWM_TNP_OPACITY | DWM_TNP_VISIBLE | DWM_TNP_SOURCECLIENTAREAONLY,
            rcDestination = new RECT { Right = _size.Width, Bottom = _size.Height },
            opacity = opacity,
            fVisible = true,
        };
        DwmUpdateThumbnailProperties(thumb, ref props);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (_thumb != IntPtr.Zero) DwmUnregisterThumbnail(_thumb);
        _host.Close();
        _snapshot.Dispose();
        base.OnFormClosed(e);
    }
}
