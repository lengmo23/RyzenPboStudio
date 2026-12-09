using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace RyzenPboStudio;

/// <summary>Glyph shown in the dialog title badge; its color follows the kind.</summary>
internal enum TitleGlyph { Info, Bolt, Warning, Error, Settings, Update, Heart }

/// <summary>Drawn caption for borderless dialogs: icon badge, title, an optional note after the title (part of it
/// can be a link), close button; dragging it moves the window.</summary>
internal sealed class DialogTitleBar : Control
{
    /// <summary>Height in 96-DPI pixels; the drawn layout scales with the actual height.</summary>
    public const int DesignHeight = 46;

    private const int WM_NCLBUTTONDOWN = 0xA1, HTCAPTION = 2;
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    private static readonly string? IconFont = new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" }
        .FirstOrDefault(n => FontFamily.Families.Any(f => f.Name == n));

    private readonly TitleGlyph _glyph;
    private bool _hoverClose, _pressClose;
    private Rectangle _linkRect;
    private bool _hoverLink;

    /// <summary>Small text after the title.</summary>
    public string? Note { get; set; }
    /// <summary>Part of <see cref="Note"/> drawn as a link to <see cref="NoteUrl"/>.</summary>
    public string? NoteLink { get; set; }
    public string? NoteUrl { get; set; }

    public DialogTitleBar(TitleGlyph glyph)
    {
        _glyph = glyph;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
               | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Top;
        Margin = Padding.Empty;
        // Kept narrow so the dialog's auto size follows its content, not this bar.
        Size = new Size(1, DesignHeight);
    }

    private float S => Height / (float)DesignHeight;

    private Rectangle CloseRect()
    {
        float s = S;
        int size = Theme.Px(28, s);
        return new Rectangle(Width - Theme.Px(10, s) - size, (Height - size) / 2, size, size);
    }

    private (Color Back, Color Fore, char Code) GlyphStyle() => _glyph switch
    {
        TitleGlyph.Bolt => (Theme.TelemetrySoft, Theme.Telemetry, ''),
        TitleGlyph.Update => (Theme.TelemetrySoft, Theme.Telemetry, ''),
        TitleGlyph.Warning => (Theme.AccentSoft, Theme.AccentHover, ''),
        TitleGlyph.Error => (Theme.AccentSoft, Theme.AccentHover, ''),
        TitleGlyph.Heart => (Theme.AccentSoft, Theme.AccentHover, ''),
        TitleGlyph.Settings => (Theme.SurfaceAlt, Theme.TextMid, ''),
        _ => (Theme.TelemetrySoft, Theme.Telemetry, ''),
    };

    protected override void OnParentChanged(EventArgs e)
    {
        base.OnParentChanged(e);
        if (Parent != null) Parent.TextChanged += (_, _) => Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float s = S;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var (back, fore, code) = GlyphStyle();
        int badge = Theme.Px(26, s);
        var badgeRect = new Rectangle(Theme.Px(14, s), (Height - badge) / 2, badge, badge);
        using (var bb = new SolidBrush(back))
        using (var bp = Theme.RoundRect(badgeRect, Theme.Px(7, s)))
            g.FillPath(bb, bp);
        if (IconFont != null)
        {
            using var iconFont = new Font(IconFont, 14f * s, GraphicsUnit.Pixel);
            TextRenderer.DrawText(g, code.ToString(), iconFont, badgeRect, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }

        var close = CloseRect();
        int textX = badgeRect.Right + Theme.Px(10, s);
        int textRight = close.Left - Theme.Px(8, s);
        var titleFlags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        string title = Parent?.Text ?? "";
        int titleRight;
        using (var titleFont = new Font(Theme.FontFamily, 13.5f * s, FontStyle.Bold, GraphicsUnit.Pixel))
        {
            TextRenderer.DrawText(g, title, titleFont, new Rectangle(textX, 0, Math.Max(0, textRight - textX), Height), Theme.TextHi, titleFlags);
            // Measured without EndEllipsis: with no width to fit, it would measure a truncated title.
            titleRight = textX + TextRenderer.MeasureText(g, title, titleFont, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
        }
        PaintNote(g, s, titleRight + Theme.Px(12, s), textRight);

        using (var cb = new SolidBrush(_hoverClose ? (_pressClose ? Theme.AccentHover : Theme.Danger) : Theme.SurfaceAlt))
        using (var cp = Theme.RoundRect(close, Theme.Px(6, s)))
            g.FillPath(cb, cp);
        int cx = close.Left + close.Width / 2, cy = close.Top + close.Height / 2;
        float half = 4.5f * s;
        using (var pen = new Pen(_hoverClose ? Color.White : Theme.TextMid, Math.Max(1.3f, 1.55f * s))
               { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawLine(pen, cx - half, cy - half, cx + half, cy + half);
            g.DrawLine(pen, cx - half, cy + half, cx + half, cy - half);
        }

        using var line = new Pen(Theme.BorderSubtle);
        g.DrawLine(line, 0, Height - 1, Width, Height - 1);
    }

    /// <summary>Draws the note left to right in pieces: plain text, the link (accent, underlined on hover), plain text.
    /// Skipped when it does not fit before the close button.</summary>
    private void PaintNote(Graphics g, float s, int x, int right)
    {
        _linkRect = Rectangle.Empty;
        if (string.IsNullOrEmpty(Note)) return;
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        using var font = new Font(Theme.FontFamily, 12f * s, FontStyle.Regular, GraphicsUnit.Pixel);
        using var linkFont = new Font(font, _hoverLink ? FontStyle.Underline : FontStyle.Regular);
        if (x + TextRenderer.MeasureText(g, Note, font, Size.Empty, flags).Width > right) return;

        int at = string.IsNullOrEmpty(NoteLink) ? -1 : Note.IndexOf(NoteLink, StringComparison.Ordinal);
        var parts = at < 0
            ? new[] { (Note, false) }
            : new[] { (Note[..at], false), (NoteLink!, true), (Note[(at + NoteLink!.Length)..], false) };
        foreach (var (text, link) in parts)
        {
            if (text.Length == 0) continue;
            var f = link ? linkFont : font;
            int w = TextRenderer.MeasureText(g, text, f, Size.Empty, flags).Width;
            var r = new Rectangle(x, 0, w, Height);
            TextRenderer.DrawText(g, text, f, r, link ? Theme.AccentHover : Theme.TextLo, flags);
            if (link) _linkRect = new Rectangle(x, Height / 2 - Theme.Px(10, s), w, Theme.Px(20, s));
            x += w;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool hot = CloseRect().Contains(e.Location);
        if (hot != _hoverClose) { _hoverClose = hot; Invalidate(); }
        bool link = !_linkRect.IsEmpty && _linkRect.Contains(e.Location);
        if (link != _hoverLink)
        {
            _hoverLink = link;
            Cursor = link ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverClose || _pressClose || _hoverLink)
        {
            _hoverClose = _pressClose = _hoverLink = false;
            Cursor = Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        if (CloseRect().Contains(e.Location)) { _pressClose = true; Invalidate(); return; }
        if (!_linkRect.IsEmpty && _linkRect.Contains(e.Location) && NoteUrl is { } url)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { ThemedDialog.Show(FindForm(), L.F("Cannot open the link: {0}\n\n{1}", ex.Message, url), L.T("Notice")); }
            return;
        }
        if (FindForm() is not { } form) return;
        ReleaseCapture();
        SendMessage(form.Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_pressClose) return;
        _pressClose = false;
        Invalidate();
        if (e.Button == MouseButtons.Left && CloseRect().Contains(e.Location))
            FindForm()?.Close();
    }
}
