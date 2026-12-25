namespace RyzenPboStudio;

/// <summary>
/// Dialog laid out in 96-DPI pixels. Under Per-Monitor V2, WinForms scales control fonts to the window's DPI but not
/// their bounds; this scales the layout to match when the dialog loads and whenever it moves to a screen at another DPI.
/// On top of DPI it applies <see cref="ScreenScale"/>, the extra scale the main window has on screens larger than 1080p,
/// or less where the dialog would not fit the work area.
/// </summary>
internal class DpiForm : Form
{
    /// <summary>Scale beyond DPI that the main window uses on its current screen; set by the main window.</summary>
    public static float ScreenScale { get; set; } = 1f;

    private float _screenScale = 1f;   // scale beyond DPI this dialog is laid out for
    // Largest scale that fits the current screen. It only goes down until the screen changes: text wraps differently at
    // each scale, so fitting both ways could alternate between two sizes.
    private float _fitLimit = float.MaxValue;
    private int _layoutDpi = 96;       // DPI the layout is scaled for
    private bool _titleOffsetDone;
    private bool _loaded;

    /// <summary>Badge glyph of the drawn title bar.</summary>
    public TitleGlyph TitleIcon { get; set; } = TitleGlyph.Info;

    /// <summary>Small text after the title in the drawn title bar; TitleNoteLink is the part linked to TitleNoteUrl.</summary>
    public string? TitleNote { get; set; }
    public string? TitleNoteLink { get; set; }
    public string? TitleNoteUrl { get; set; }

    private DialogTitleBar? _titleBar;

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>A fixed dialog loses the native caption for the drawn <see cref="DialogTitleBar"/>.</summary>
    protected override void CreateHandle()
    {
        if (FormBorderStyle == FormBorderStyle.FixedDialog)
        {
            var client = ClientSize;
            FormBorderStyle = FormBorderStyle.None;
            _titleBar = new DialogTitleBar(TitleIcon) { Note = TitleNote, NoteLink = TitleNoteLink, NoteUrl = TitleNoteUrl };
            Controls.Add(_titleBar);
            // A fixed-size dialog grows by the bar so its content keeps the room it was laid out for.
            if (!AutoSize) ClientSize = new Size(client.Width, client.Height + _titleBar.Height);
        }
        base.CreateHandle();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            if (_titleBar != null)
                cp.ClassStyle |= 0x00020000;   // CS_DROPSHADOW
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (_titleBar == null) return;
        try
        {
            int round = 2;   // DWMWCP_ROUND, Windows 11 only
            DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));   // DWMWA_WINDOW_CORNER_PREFERENCE
            int border = ColorTranslator.ToWin32(Theme.Border);
            DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int));  // DWMWA_BORDER_COLOR
        }
        catch { /* Square corners are acceptable. */ }
    }

    // Load runs again each time a kept dialog is shown modally (its handle is recreated), so the title bar offset
    // is applied once and the DPI scale only by the change since the last layout.
    protected override void OnLoad(EventArgs e)
    {
        // Content placed at the top sits below the title bar; docked content is already arranged by docking.
        if (_titleBar != null && !_titleOffsetDone)
        {
            foreach (Control c in Controls)
                if (c != _titleBar && c.Dock == DockStyle.None)
                    c.Top += _titleBar.Height;
            _titleOffsetDone = true;
        }
        // Every control gets its own font before the dialog can move to a screen at another DPI (see MainForm.FitToScreen).
        if (!_loaded) MainForm.ScaleAllFonts(this, 1f);
        _loaded = true;
        float f = DeviceDpi / (float)_layoutDpi;
        if (Math.Abs(f - 1f) > 0.01f)
            Scale(new SizeF(f, f));
        _layoutDpi = DeviceDpi;
        _fitLimit = float.MaxValue;
        FitScreenScale();
        base.OnLoad(e);
        FitScreenScale();   // centering may have moved it to a screen at another DPI
        Recenter();
    }

    /// <summary>A dialog kept and shown again follows the main window's current screen scale.</summary>
    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible && IsHandleCreated && FitScreenScale())
            Recenter();
    }

    /// <summary>Scales layout and fonts (Scale leaves fonts alone) to the current ScreenScale, or to what fits the work
    /// area; false when unchanged.</summary>
    private bool FitScreenScale()
    {
        var wa = Screen.FromControl(this).WorkingArea;
        var size = AutoSize ? GetPreferredSize(Size.Empty) : Size;   // Size itself is capped at about the size of the screen
        float target = Math.Min(ScreenScale, _fitLimit);
        float w = size.Width / _screenScale * target, h = size.Height / _screenScale * target;
        if (w > wa.Width || h > wa.Height)
            target = _fitLimit = target * Math.Min((wa.Width - FitMargin) / w, (wa.Height - FitMargin) / h);
        float rel = target / _screenScale;
        if (Math.Abs(rel - 1f) <= 0.01f) return false;
        _screenScale = target;
        MainForm.ScaleAllFonts(this, rel);
        Scale(new SizeF(rel, rel));
        return true;
    }

    private const int FitMargin = 16;   // covers text that wraps to more lines at the smaller scale

    private bool _inSizeMove;

    /// <summary>A dialog that grew past the work area, or whose screen changed, is fitted again.</summary>
    private void Refit()
    {
        if (Visible && !_inSizeMove && FitScreenScale()) Recenter();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (_loaded && Visible && !_inSizeMove && Height > Screen.FromControl(this).WorkingArea.Height)
            BeginInvoke(Refit);
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_ENTERSIZEMOVE = 0x0231, WM_EXITSIZEMOVE = 0x0232;
        if (m.Msg == WM_ENTERSIZEMOVE) _inSizeMove = true;
        base.WndProc(ref m);
        if (m.Msg != WM_EXITSIZEMOVE) return;
        _inSizeMove = false;
        if (Height > Screen.FromControl(this).WorkingArea.Height) Refit();
    }

    private void Recenter()
    {
        // Centering ran before a DPI change on the way to the owner's screen resized the dialog.
        if (StartPosition == FormStartPosition.CenterParent && Owner != null)
            CenterToParent();
        else if (StartPosition == FormStartPosition.CenterScreen)
            CenterToScreen();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        e.Cancel = true;   // WinForms would resize only the window
        base.OnDpiChanged(e);
        float f = (float)e.DeviceDpiNew / e.DeviceDpiOld;
        Font = new Font(Font.FontFamily, Font.Size * f, Font.Style);   // a cancelled event leaves the form's own font
        Scale(new SizeF(f, f));
        _layoutDpi = e.DeviceDpiNew;
        _fitLimit = float.MaxValue;
        Location = e.SuggestedRectangle.Location;
        if (_loaded && !_inSizeMove) BeginInvoke(Refit);
    }

    /// <summary>Size the window takes at the new DPI, so the system places SuggestedRectangle for it.</summary>
    protected override bool OnGetDpiScaledSize(int deviceDpiOld, int deviceDpiNew, ref Size desiredSize)
    {
        desiredSize = ScaledSize(Size, deviceDpiOld, deviceDpiNew);
        return true;
    }

    internal static Size ScaledSize(Size size, int dpiOld, int dpiNew) =>
        new((int)Math.Round(size.Width * (double)dpiNew / dpiOld), (int)Math.Round(size.Height * (double)dpiNew / dpiOld));

    /// <summary>Adds a control built in 96-DPI pixels that uses the dialog font. Before the dialog loads it is scaled with
    /// the dialog; afterwards it is scaled here.</summary>
    public void AddScaled(Control parent, Control c)
    {
        if (!_loaded)
        {
            parent.Controls.Add(c);
            return;
        }
        // The dialog font at scale 1; like every other font it follows the DPI once the handle exists.
        c.Font = new Font(Font.FontFamily, Font.Size * MainForm.SystemDpi / (_layoutDpi * _screenScale), Font.Style);
        parent.Controls.Add(c);
        MainForm.ScaleAllFonts(c, _screenScale);
        float f = _layoutDpi / 96f * _screenScale;
        c.Scale(new SizeF(f, f));
    }

    /// <summary>Converts a size measured while building a layout to 96-DPI pixels. Fonts and system metrics are at the
    /// system DPI there, so an unconverted size would be scaled twice.</summary>
    public static int DesignPx(int measured) => (int)Math.Ceiling(measured * 96f / MainForm.SystemDpi);

    /// <summary>Keeps the height of <paramref name="box"/> at its content's plus <paramref name="pad"/>, within
    /// <paramref name="min"/> and <paramref name="max"/> (96-DPI pixels). Works from live sizes, as text wraps differently
    /// at each scale; the scale is the box's width over its <paramref name="designWidth"/>.</summary>
    public static void FitHeight(Control box, int designWidth, Control content, int pad, int min = 0, int max = 10000)
    {
        void Fit()
        {
            float s = box.Width / (float)designWidth;
            box.Height = (int)Math.Round(Math.Clamp(content.Height + pad * s, min * s, max * s));
        }
        box.Width = designWidth;
        content.SizeChanged += (_, _) => Fit();
        box.SizeChanged += (_, _) => Fit();
        Fit();
    }
}
