namespace RyzenPboStudio;

/// <summary>
/// Dialog laid out in 96-DPI pixels. Under Per-Monitor V2, WinForms scales control fonts to the window's DPI but not
/// their bounds; this scales the layout to match when the dialog loads and whenever it moves to a screen at another DPI.
/// On top of DPI it applies <see cref="ScreenScale"/>, the extra scale the main window has on screens larger than 1080p.
/// </summary>
internal class DpiForm : Form
{
    /// <summary>Scale beyond DPI that the main window uses on its current screen; set by the main window.</summary>
    public static float ScreenScale { get; set; } = 1f;

    private float _screenScale = 1f;   // ScreenScale this dialog is laid out for
    private int _layoutDpi = 96;       // DPI the layout is scaled for
    private bool _titleOffsetDone;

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
        float f = DeviceDpi / (float)_layoutDpi;
        if (Math.Abs(f - 1f) > 0.01f)
            Scale(new SizeF(f, f));
        _layoutDpi = DeviceDpi;
        FitScreenScale();
        base.OnLoad(e);
        Recenter();
    }

    /// <summary>A dialog kept and shown again follows the main window's current screen scale.</summary>
    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible && IsHandleCreated && FitScreenScale())
            Recenter();
    }

    /// <summary>Scales layout and fonts (Scale leaves fonts alone) to the current ScreenScale; false when unchanged.</summary>
    private bool FitScreenScale()
    {
        float rel = ScreenScale / _screenScale;
        if (Math.Abs(rel - 1f) <= 0.01f) return false;
        _screenScale = ScreenScale;
        MainForm.ScaleAllFonts(this, rel);
        Scale(new SizeF(rel, rel));
        return true;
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
        Scale(new SizeF(f, f));
        _layoutDpi = e.DeviceDpiNew;
        Location = e.SuggestedRectangle.Location;
    }
}
