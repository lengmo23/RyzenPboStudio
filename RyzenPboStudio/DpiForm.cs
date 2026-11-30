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

    protected override void OnLoad(EventArgs e)
    {
        float f = DeviceDpi / 96f;
        if (Math.Abs(f - 1f) > 0.01f)
            Scale(new SizeF(f, f));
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
        Location = e.SuggestedRectangle.Location;
    }
}
