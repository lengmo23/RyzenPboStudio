using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace RyzenPboStudio;

/// <summary>Obsidian Slate + AMD Red + Precision Cyan theme tokens and drawing helpers.</summary>
internal static class Theme
{
    public static readonly Color RailBg = Color.FromArgb(0x0B, 0x0E, 0x14);
    public static readonly Color Bg = Color.FromArgb(0x0F, 0x13, 0x1A);
    public static readonly Color Surface = Color.FromArgb(0x16, 0x1B, 0x24);
    public static readonly Color SurfaceAlt = Color.FromArgb(0x1E, 0x25, 0x32);
    public static readonly Color SurfaceHover = Color.FromArgb(0x27, 0x30, 0x41);
    public static readonly Color WellBg = Color.FromArgb(0x11, 0x15, 0x1D);
    public static readonly Color Border = Color.FromArgb(0x25, 0x2D, 0x3D);
    public static readonly Color BorderSubtle = Color.FromArgb(0x1C, 0x23, 0x30);
    public static readonly Color SpinButton = Color.FromArgb(0x27, 0x30, 0x41);
    public static readonly Color SpinBorder = Color.FromArgb(0x35, 0x41, 0x57);
    public static readonly Color TextHi = Color.FromArgb(0xED, 0xF1, 0xF7);
    public static readonly Color TextMid = Color.FromArgb(0xA8, 0xB3, 0xC4);
    public static readonly Color TextLo = Color.FromArgb(0x6B, 0x76, 0x89);
    public static readonly Color Accent = Color.FromArgb(0xE2, 0x23, 0x1A);
    public static readonly Color AccentHover = Color.FromArgb(0xF2, 0x47, 0x3F);
    public static readonly Color AccentSoft = Color.FromArgb(0x33, 0x17, 0x18);
    public static readonly Color AccentSoftHover = Color.FromArgb(0x45, 0x1C, 0x1D);
    public static readonly Color AccentText = Color.White;
    public static readonly Color Telemetry = Color.FromArgb(0x38, 0xBD, 0xF8);
    public static readonly Color TelemetrySoft = Color.FromArgb(0x13, 0x26, 0x38);
    public static readonly Color Success = Color.FromArgb(0x22, 0xC5, 0x5E);
    public static readonly Color Warn = Color.FromArgb(0xEA, 0xB3, 0x08);
    public static readonly Color Danger = Color.FromArgb(0xEF, 0x44, 0x44);
    public static readonly Color Gold = Color.FromArgb(0xFB, 0xBF, 0x24);
    public static readonly Color GoldSoft = Color.FromArgb(0x33, 0x2B, 0x18);
    public static readonly Color Silver = Color.FromArgb(0xCB, 0xD5, 0xE1);

    public const string FontFamily = "Microsoft YaHei UI";

    /// <summary>Small arrow centered in r for the drop-down and spin buttons; dimmer when disabled. Drawn as whole pixel
    /// rows (7, 5, 3, 1 wide at scale 1) so up and down arrows match exactly, which polygon filling does not guarantee.</summary>
    public static void FillArrow(Graphics g, Rectangle r, bool up, bool enabled, float s)
    {
        int rows = Px(4, s);
        int left = r.X + (r.Width - (2 * rows - 1)) / 2, top = r.Y + (r.Height - rows) / 2;
        using var brush = new SolidBrush(enabled ? TextHi : TextLo);
        for (int i = 0; i < rows; i++)
            g.FillRectangle(brush, left + i, up ? top + rows - 1 - i : top + i, 2 * (rows - i) - 1, 1);
    }

    /// <summary>DPI factor for fixed pixel sizes in custom painting (radii, strokes, paddings), so a screen above 100%
    /// looks as it did when DWM stretched the window there and 100% screens are unchanged.</summary>
    public static float ScaleOf(Control c) => c.DeviceDpi / 96f;

    /// <summary>Scale of a control font over its design size, for fonts derived from it. Goes down to 0.5 on a 100% screen
    /// when the system DPI is 200%, so the lower limit follows the system DPI.</summary>
    public static float FontScale(float size, float designSize) => Math.Max(0.6f * 96f / MainForm.SystemDpi, size / designSize);

    /// <summary>Design pixels scaled by <paramref name="s"/>.</summary>
    public static int Px(int px, float s) => (int)Math.Round(px * s);

    /// <summary>Whole-pixel line width for a scale, so 1 px lines stay sharp.</summary>
    public static int Stroke(float s) => Math.Max(1, (int)Math.Round(s));

    /// <summary>Border of a number or drop-down box, drawn inside its bounds.</summary>
    public static void DrawFrame(Graphics g, Size size, float s)
    {
        int sw = Stroke(s);
        using var line = new SolidBrush(SpinBorder);
        g.FillRectangle(line, 0, 0, size.Width, sw);
        g.FillRectangle(line, 0, size.Height - sw, size.Width, sw);
        g.FillRectangle(line, 0, sw, sw, size.Height - 2 * sw);
        g.FillRectangle(line, size.Width - sw, sw, sw, size.Height - 2 * sw);
    }

    public static GraphicsPath RoundRect(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        if (r.Width <= 0 || r.Height <= 0)
        {
            path.AddRectangle(new Rectangle(r.X, r.Y, Math.Max(1, r.Width), Math.Max(1, r.Height)));
            path.CloseFigure();
            return path;
        }
        int d = radius * 2;
        if (d <= 0 || d > r.Width || d > r.Height)
        {
            path.AddRectangle(r);
            path.CloseFigure();
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

/// <summary>Rounded card panel.</summary>
internal sealed class Card : Panel
{
    public int Radius { get; set; } = 10;
    public Color Fill { get; set; } = Theme.Surface;
    public Color Stroke { get; set; } = Theme.Border;

    public Card()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
               | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        // UserPaint skips background fill, so clear the corners outside the rounded path
        // with the parent color to avoid stale buffer pixels.
        e.Graphics.Clear(Parent?.BackColor ?? BackColor);
        if (Width <= 1 || Height <= 1) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        float s = Theme.ScaleOf(this);
        int sw = Theme.Stroke(s), inset = sw / 2;
        var r = new Rectangle(inset, inset, Width - 1 - 2 * inset, Height - 1 - 2 * inset);
        using var path = Theme.RoundRect(r, Theme.Px(Radius, s));
        using var b = new SolidBrush(Fill);
        using var pen = new Pen(Stroke, sw);
        e.Graphics.FillPath(b, path);
        e.Graphics.DrawPath(pen, path);
    }
}

internal enum PillIcon { None, Export, Trash, Detach, Chart, Matrix }

/// <summary>Flat rounded button with hover, pressed, and disabled states.</summary>
internal sealed class PillButton : Button
{
    public int Radius { get; set; } = 8;
    public Color Normal { get; set; } = Theme.Accent;
    public Color Hover { get; set; } = Theme.AccentHover;
    public Color Disabled { get; set; } = Theme.SurfaceAlt;
    /// <summary>Optional outline for secondary/selected buttons; disabled outlines become border gray.</summary>
    public Color Outline { get; set; } = Color.Empty;
    /// <summary>Optional text color while hovered.</summary>
    public Color HoverText { get; set; } = Color.Empty;
    /// <summary>Optional line icon drawn left of the text.</summary>
    public PillIcon Icon { get; set; } = PillIcon.None;

    private bool _hover;
    private bool _pressed;
    private bool _softDisabled;

    /// <summary>Renders and behaves like a disabled button while keeping the Win32 HWND enabled
    /// so ToolTip hover text stays visible without flickering.</summary>
    public bool SoftDisabled
    {
        get => _softDisabled;
        set
        {
            if (_softDisabled == value) return;
            _softDisabled = value;
            if (value) { _hover = false; _pressed = false; }
            Cursor = IsInteractive ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    private bool IsInteractive => Enabled && !_softDisabled;

    public PillButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
               | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        TabStop = false;
        ForeColor = Theme.AccentText;
        BackColor = Theme.Bg;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { if (IsInteractive) { _hover = true; Invalidate(); } base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (IsInteractive && e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnClick(EventArgs e) { if (_softDisabled) return; base.OnClick(e); }
    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!Enabled) { _hover = false; _pressed = false; }
        Cursor = IsInteractive ? Cursors.Hand : Cursors.Default;
        Invalidate();
        base.OnEnabledChanged(e);
    }

    // A button hidden by its own click gets no mouse-leave.
    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible) { _hover = false; _pressed = false; }
        base.OnVisibleChanged(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        // Clear outside corners with the parent surface color before drawing.
        e.Graphics.Clear((Parent as Card)?.Fill ?? Parent?.BackColor ?? BackColor);
        if (Width <= 1 || Height <= 1) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        float s = Theme.ScaleOf(this);
        int radius = Theme.Px(Radius, s);
        using var path = Theme.RoundRect(r, radius);
        bool active = IsInteractive;
        Color fill = !active ? Disabled : (_pressed ? BlendDown(_hover ? Hover : Normal) : (_hover ? Hover : Normal));
        using var b = new SolidBrush(fill);
        e.Graphics.FillPath(b, path);
        if (Outline != Color.Empty)
        {
            // Inset the outline so its stroke stays within the control bounds.
            int sw = Theme.Stroke(s);
            using var op = Theme.RoundRect(new Rectangle(sw, sw, Width - 1 - 2 * sw, Height - 1 - 2 * sw), Math.Max(1, radius - sw));
            using var pen = new Pen(active ? Outline : Theme.Border, 1.35f * sw);
            e.Graphics.DrawPath(pen, op);
        }
        Color textColor = !active ? Theme.TextLo : _hover && HoverText != Color.Empty ? HoverText : ForeColor;
        const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        if (Icon == PillIcon.None)
        {
            TextRenderer.DrawText(e.Graphics, Text, Font, r, textColor, flags | TextFormatFlags.HorizontalCenter);
            return;
        }
        // The icon and the text are centered together.
        int icon = (int)Math.Round(Height * (Text.Length == 0 ? 0.5f : 0.43f)), gap = Text.Length == 0 ? 0 : (int)Math.Round(Height * 0.2f);
        int textW = TextRenderer.MeasureText(e.Graphics, Text, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
        int x = Math.Max(gap, (Width - icon - gap - textW) / 2);
        DrawIcon(e.Graphics, new RectangleF(x, (Height - icon) / 2f, icon, icon), Icon, textColor);
        int textX = x + icon + gap;
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(textX, 0, Math.Max(1, Width - textX), Height - 1), textColor, flags);
    }

    private static void DrawIcon(Graphics g, RectangleF r, PillIcon icon, Color color)
    {
        using var pen = new Pen(color, Math.Max(1.2f, r.Width / 10f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        PointF P(float x, float y) => new(r.X + r.Width * x, r.Y + r.Height * y);
        switch (icon)
        {
            case PillIcon.Matrix:
                using (var fill = new SolidBrush(color))
                using (var faint = new SolidBrush(Color.FromArgb(95, color)))
                    for (int i = 0; i < 9; i++)
                    {
                        var corner = P(i % 3 * .36f, i / 3 * .36f);
                        g.FillRectangle(i is 2 or 4 or 5 or 7 ? fill : faint, corner.X, corner.Y, r.Width * .28f, r.Height * .28f);
                    }
                break;
            case PillIcon.Chart:
                g.DrawLines(pen, new[] { P(.04f, .04f), P(.04f, .96f), P(.96f, .96f) });
                g.DrawLines(pen, new[] { P(.23f, .67f), P(.44f, .40f), P(.65f, .54f), P(.96f, .12f) });
                break;
            case PillIcon.Export: // Arrow leaving a tray.
                g.DrawLine(pen, P(0.50f, 0.64f), P(0.50f, 0.06f));
                g.DrawLines(pen, new[] { P(0.27f, 0.29f), P(0.50f, 0.06f), P(0.73f, 0.29f) });
                g.DrawLines(pen, new[] { P(0.06f, 0.62f), P(0.06f, 0.94f), P(0.94f, 0.94f), P(0.94f, 0.62f) });
                break;
            case PillIcon.Trash:
                g.DrawLine(pen, P(0.06f, 0.22f), P(0.94f, 0.22f));
                g.DrawLines(pen, new[] { P(0.35f, 0.22f), P(0.35f, 0.05f), P(0.65f, 0.05f), P(0.65f, 0.22f) });
                g.DrawLines(pen, new[] { P(0.17f, 0.22f), P(0.23f, 0.95f), P(0.77f, 0.95f), P(0.83f, 0.22f) });
                g.DrawLine(pen, P(0.41f, 0.43f), P(0.41f, 0.74f));
                g.DrawLine(pen, P(0.59f, 0.43f), P(0.59f, 0.74f));
                break;
            case PillIcon.Detach: // Arrow leaving a window.
                g.DrawLines(pen, new[] { P(0.42f, 0.14f), P(0.08f, 0.14f), P(0.08f, 0.92f), P(0.86f, 0.92f), P(0.86f, 0.58f) });
                g.DrawLine(pen, P(0.46f, 0.54f), P(0.94f, 0.06f));
                g.DrawLines(pen, new[] { P(0.62f, 0.06f), P(0.94f, 0.06f), P(0.94f, 0.38f) });
                break;
        }
    }

    private static Color BlendDown(Color c) =>
        Color.FromArgb(c.A, Math.Max(0, c.R - 14), Math.Max(0, c.G - 14), Math.Max(0, c.B - 14));
}

internal enum NavIconKind { Sliders, Pulse, Memory, Terminal }

/// <summary>Left navigation rail item with vector icon, hover pill, and red active indicator bar.</summary>
internal sealed class NavRailButton : Button
{
    public bool Active { get; set; }
    public NavIconKind IconKind { get; set; }

    private static readonly Color ActiveFill = Color.FromArgb(0x1B, 0x22, 0x30);
    private static readonly Color HoverFill = Color.FromArgb(0x15, 0x1B, 0x26);

    private bool _hover;

    public NavRailButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
               | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        TabStop = false;
        BackColor = Theme.RailBg;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? BackColor);
        if (Width <= 2 || Height <= 2) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float dpi = Theme.ScaleOf(this);

        if (Active || _hover)
        {
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = Theme.RoundRect(r, Theme.Px(8, dpi));
            using var bg = new SolidBrush(Active ? ActiveFill : HoverFill);
            g.FillPath(bg, path);
        }

        if (Active)
        {
            int barH = Math.Max(10, Height - Theme.Px(16, dpi));
            int barW = Theme.Px(3, dpi);
            var bar = new Rectangle(barW, (Height - barH) / 2, barW, barH);
            using var barPath = Theme.RoundRect(bar, Theme.Px(1, dpi));
            using var accent = new SolidBrush(Theme.Accent);
            g.FillPath(accent, barPath);
        }

        float scale = Height / 40f;
        int iconSize = Math.Max(12, (int)Math.Round(16 * scale));
        int iconX = (int)Math.Round(16 * scale);
        int iconY = (Height - iconSize) / 2;
        Color iconColor = Active ? Theme.Accent : (_hover ? Theme.TextHi : Theme.TextLo);
        DrawNavIcon(g, new Rectangle(iconX, iconY, iconSize, iconSize), IconKind, iconColor);

        int textLeft = iconX + iconSize + (int)Math.Round(11 * scale);
        var textRect = new Rectangle(textLeft, 0, Math.Max(0, Width - textLeft - 8), Height);
        Color fore = Active || _hover ? Theme.TextHi : Theme.TextMid;
        TextRenderer.DrawText(g, Text, Font, textRect, fore,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }

    private static void DrawNavIcon(Graphics g, Rectangle r, NavIconKind kind, Color color)
    {
        float stroke = Math.Max(1.3f, r.Width / 10.5f);
        using var pen = new Pen(color, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        using var fill = new SolidBrush(color);

        float x = r.X, y = r.Y, w = r.Width, h = r.Height;
        switch (kind)
        {
            case NavIconKind.Sliders:
            {
                float[] ys = { y + h * 0.22f, y + h * 0.50f, y + h * 0.78f };
                float[] kx = { x + w * 0.34f, x + w * 0.68f, x + w * 0.44f };
                float kr = Math.Max(1.8f, w * 0.13f);
                for (int i = 0; i < 3; i++)
                {
                    g.DrawLine(pen, x + 1, ys[i], x + w - 1, ys[i]);
                    g.FillEllipse(fill, kx[i] - kr, ys[i] - kr, kr * 2, kr * 2);
                }
                break;
            }
            case NavIconKind.Pulse:
            {
                var pts = new[]
                {
                    new PointF(x + w * 0.05f, y + h * 0.54f),
                    new PointF(x + w * 0.26f, y + h * 0.54f),
                    new PointF(x + w * 0.39f, y + h * 0.18f),
                    new PointF(x + w * 0.56f, y + h * 0.84f),
                    new PointF(x + w * 0.70f, y + h * 0.42f),
                    new PointF(x + w * 0.80f, y + h * 0.54f),
                    new PointF(x + w * 0.95f, y + h * 0.54f),
                };
                g.DrawLines(pen, pts);
                break;
            }
            case NavIconKind.Memory:
            {
                // DIMM: module body with three chips and four contact pins.
                var body = new Rectangle(r.X + 1, r.Y + (int)Math.Round(h * 0.2f), Math.Max(4, r.Width - 2), Math.Max(4, (int)Math.Round(h * 0.48f)));
                using var bodyPath = Theme.RoundRect(body, 2);
                g.DrawPath(pen, bodyPath);
                for (int i = 0; i < 3; i++)
                {
                    float cx = x + w * (0.28f + 0.22f * i);
                    g.DrawLine(pen, cx, body.Top + h * 0.13f, cx, body.Bottom - h * 0.13f);
                }
                for (int i = 0; i < 4; i++)
                {
                    float px = x + w * (0.2f + 0.2f * i);
                    g.DrawLine(pen, px, body.Bottom + h * 0.1f, px, body.Bottom + h * 0.24f);
                }
                break;
            }
            case NavIconKind.Terminal:
            {
                using var box = Theme.RoundRect(new Rectangle(r.X + 1, r.Y + 2, Math.Max(4, r.Width - 2), Math.Max(4, r.Height - 4)), 3);
                g.DrawPath(pen, box);
                g.DrawLine(pen, x + w * 0.26f, y + h * 0.38f, x + w * 0.44f, y + h * 0.52f);
                g.DrawLine(pen, x + w * 0.26f, y + h * 0.66f, x + w * 0.44f, y + h * 0.52f);
                g.DrawLine(pen, x + w * 0.52f, y + h * 0.66f, x + w * 0.74f, y + h * 0.66f);
                break;
            }
        }
    }
}

/// <summary>Modern pill toggle switch with left-aligned label text.</summary>
internal sealed class AccentToggle : Control
{
    private bool _checked;
    private bool _hover;

    public bool Checked
    {
        get => _checked;
        set { if (_checked != value) { _checked = value; Invalidate(); } }
    }

    public AccentToggle()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
               | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.RailBg;
        ForeColor = Theme.TextMid;
    }

    protected override void OnMouseMove(MouseEventArgs e) { SetHover(HitTrack(e.Location)); base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { SetHover(false); base.OnMouseLeave(e); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

    // Only the switch itself toggles; clicks on the label are ignored.
    protected override void OnClick(EventArgs e)
    {
        if (e is MouseEventArgs me && !HitTrack(me.Location)) return;
        base.OnClick(e);
    }

    private void SetHover(bool on)
    {
        if (_hover == on) return;
        _hover = on;
        Cursor = on ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    private float PaintScale => Math.Max(0.75f, Height / 30f);
    internal RectangleF Track
    {
        get
        {
            float s = PaintScale, w = Math.Max(28, 34 * s), h = Math.Max(15, 18 * s);
            float center = (Height - 1) / 2f - (Text.Length == 0 ? 0 : 1);
            return new RectangleF(Width - w - 2 * s - .5f, center - h / 2, w, h);
        }
    }

    internal bool HitTrack(Point p) => Track.Contains(p);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? BackColor);
        if (Width <= 4 || Height <= 4) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float s = PaintScale;
        var track = Track;

        var textRect = new Rectangle((int)Math.Round(4 * s), 0, Math.Max(0, (int)Math.Round(track.Left - 10 * s)), Height);
        Color fore = _checked ? Theme.TextHi : Theme.TextMid;
        TextRenderer.DrawText(g, Text, Font, textRect, fore,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        using var trackPath = new GraphicsPath();
        trackPath.AddArc(track.Left, track.Top, track.Height, track.Height, 90, 180);
        trackPath.AddArc(track.Right - track.Height, track.Top, track.Height, track.Height, 270, 180);
        trackPath.CloseFigure();
        Color trackFill = _checked ? (_hover ? Theme.AccentHover : Theme.Accent)
                                   : (_hover ? Color.FromArgb(0x2A, 0x33, 0x45) : Theme.SurfaceAlt);
        using var trackBrush = new SolidBrush(trackFill);
        g.FillPath(trackBrush, trackPath);
        if (!_checked)
        {
            using var borderPen = new Pen(_hover ? Theme.SpinBorder : Theme.Border, Theme.Stroke(Theme.ScaleOf(this)));
            g.DrawPath(borderPen, trackPath);
        }

        float knobPad = Math.Max(2, 2.5f * s);
        float knobD = track.Height - knobPad * 2;
        float knobX = _checked ? track.Right - knobPad - knobD : track.Left + knobPad;
        using var knobBrush = new SolidBrush(_checked ? Theme.AccentText : _hover ? Theme.TextHi : Theme.TextMid);
        g.FillEllipse(knobBrush, knobX, track.Top + knobPad, knobD, knobD);
    }
}

/// <summary>Dark look for flat drop-down ComboBoxes: WinForms paints their button, border and list highlight in
/// system colors, so items are owner-drawn and the button and border are drawn over each WM_PAINT.</summary>
internal sealed class DarkCombo : NativeWindow
{
    private const int FadeMs = 200;
    private const int GWL_EXSTYLE = -20, WS_EX_LAYERED = 0x80000, LWA_ALPHA = 2;
    private const int GWL_STYLE = -16, ES_CENTER = 0x1;
    private const int WM_PAINT = 0x000F, WM_ERASEBKGND = 0x0014, WM_SIZE = 0x0005;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct PAINTSTRUCT
    {
        public IntPtr hdc;
        public bool fErase;
        public RECT rcPaint;
        public bool fRestore;
        public bool fIncUpdate;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] rgbReserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct COMBOBOXINFO
    {
        public int cbSize;
        public RECT rcItem, rcButton;
        public int stateButton;
        public IntPtr hwndCombo, hwndItem, hwndList;
    }

    [DllImport("user32.dll")] private static extern bool GetComboBoxInfo(IntPtr hwnd, ref COMBOBOXINFO info);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr BeginPaint(IntPtr hwnd, out PAINTSTRUCT lpPaint);
    [DllImport("user32.dll")] private static extern bool EndPaint(IntPtr hwnd, ref PAINTSTRUCT lpPaint);

    private readonly ComboBox _combo;
    private readonly bool _center;
    private readonly bool _rounded;
    private readonly System.Windows.Forms.Timer _fade = new() { Interval = 15 };
    private readonly Stopwatch _fadeClock = new();
    private IntPtr _list;

    private DarkCombo(ComboBox combo, bool center, bool rounded)
    {
        _combo = combo;
        _center = center;
        _rounded = rounded;
        // The handlers keep this instance alive for as long as the combo.
        combo.HandleCreated += (_, _) =>
        {
            AssignHandle(combo.Handle);
            CenterEdit();
        };
        combo.HandleDestroyed += (_, _) => ReleaseHandle();
        if (combo.IsHandleCreated)
        {
            AssignHandle(combo.Handle);
            CenterEdit();
        }
        combo.DropDown += (_, _) => StartFade();
        combo.DropDownClosed += (_, _) => EndFade();
        combo.Disposed += (_, _) => _fade.Dispose();
        combo.FontChanged += (_, _) => DropSelection();
        _fade.Tick += (_, _) => StepFade();
    }

    /// <summary>An editable combo selects its whole text when resized or given a new font; this drops that highlight
    /// unless the user is in the box.</summary>
    private void DropSelection()
    {
        if (_combo.DropDownStyle == ComboBoxStyle.DropDown && _combo.IsHandleCreated && !_combo.Focused)
            _combo.SelectionLength = 0;
    }

    /// <summary>Centers the text of an editable (DropDown) combo's edit box.</summary>
    private void CenterEdit()
    {
        if (!_center || _combo.DropDownStyle != ComboBoxStyle.DropDown) return;
        var info = new COMBOBOXINFO { cbSize = Marshal.SizeOf<COMBOBOXINFO>() };
        if (!GetComboBoxInfo(_combo.Handle, ref info) || info.hwndItem == IntPtr.Zero) return;
        SetWindowLong(info.hwndItem, GWL_STYLE, GetWindowLong(info.hwndItem, GWL_STYLE) | ES_CENTER);
    }

    /// <summary>The drop-down list fades in: CBN_DROPDOWN arrives before the list is shown, so it starts transparent
    /// and its alpha rises over FadeMs with an ease-out curve.</summary>
    private void StartFade()
    {
        var info = new COMBOBOXINFO { cbSize = Marshal.SizeOf<COMBOBOXINFO>() };
        if (!GetComboBoxInfo(_combo.Handle, ref info) || info.hwndList == IntPtr.Zero) return;
        _list = info.hwndList;
        SetWindowLong(_list, GWL_EXSTYLE, GetWindowLong(_list, GWL_EXSTYLE) | WS_EX_LAYERED);
        SetLayeredWindowAttributes(_list, 0, 0, LWA_ALPHA);
        _fadeClock.Restart();
        _fade.Start();
    }

    private void StepFade()
    {
        double t = Math.Min(1.0, _fadeClock.ElapsedMilliseconds / (double)FadeMs);
        double eased = 1 - (1 - t) * (1 - t);
        if (_list != IntPtr.Zero) SetLayeredWindowAttributes(_list, 0, (byte)Math.Round(255 * eased), LWA_ALPHA);
        if (t >= 1) _fade.Stop();
    }

    private void EndFade()
    {
        _fade.Stop();
        if (_list != IntPtr.Zero) SetLayeredWindowAttributes(_list, 0, 255, LWA_ALPHA);
    }

    /// <param name="center">Center item text, for short values; otherwise left-aligned.</param>
    /// <param name="rounded">Borderless rounded box with a bare arrow, matching the ghost buttons.</param>
    public static void Apply(ComboBox combo, bool center = false, bool rounded = false)
    {
        combo.DrawMode = DrawMode.OwnerDrawFixed;
        combo.DrawItem += (_, e) => DrawItem(combo, e, center);
        combo.EnabledChanged += (_, _) => combo.Invalidate();
        combo.SelectedIndexChanged += (_, _) => combo.Invalidate();
        combo.TextChanged += (_, _) => combo.Invalidate();
        combo.ForeColorChanged += (_, _) => combo.Invalidate();
        _ = new DarkCombo(combo, center, rounded);
    }

    /// <summary>The list highlight uses the hover color instead of the system blue.</summary>
    private static void DrawItem(ComboBox cb, DrawItemEventArgs e, bool center)
    {
        if (e.Index < 0) return;
        bool inList = (e.State & DrawItemState.ComboBoxEdit) == 0;
        bool hot = inList && (e.State & DrawItemState.Selected) != 0;
        using (var bg = new SolidBrush(hot ? Theme.SurfaceHover : Theme.SurfaceAlt)) e.Graphics.FillRectangle(bg, e.Bounds);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis
                  | (center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left);
        // The closed box uses the combo's ForeColor, so callers can mark a pending value.
        var bounds = center ? e.Bounds : Rectangle.FromLTRB(e.Bounds.Left + Theme.Px(4, Theme.ScaleOf(cb)), e.Bounds.Top, e.Bounds.Right, e.Bounds.Bottom);
        TextRenderer.DrawText(e.Graphics, cb.GetItemText(cb.Items[e.Index]), cb.Font, bounds,
                              inList ? Theme.TextHi : cb.Enabled ? cb.ForeColor : Theme.TextLo, flags);
    }

    private void PaintClosed(IntPtr hdc)
    {
        if (_rounded)
        {
            PaintRounded(hdc);
            return;
        }
        using var g = Graphics.FromHdc(hdc);
        float s = Theme.ScaleOf(_combo);
        int bw = SystemInformation.GetVerticalScrollBarWidthForDpi(_combo.DeviceDpi);
        var btn = new Rectangle(_combo.Width - bw - 2, 1, bw + 1, _combo.Height - 2);
        using (var textBg = new SolidBrush(Theme.SurfaceAlt)) g.FillRectangle(textBg, 0, 0, btn.Left, _combo.Height);
        using (var btnBg = new SolidBrush(Theme.SpinButton)) g.FillRectangle(btnBg, btn);

        // An editable combo's edit box draws its own text.
        string text = _combo.DropDownStyle == ComboBoxStyle.DropDown ? ""
            : (_combo.SelectedIndex >= 0 ? _combo.GetItemText(_combo.Items[_combo.SelectedIndex]) : _combo.Text) ?? "";
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis
                  | (_center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left);
        var textRect = _center
            ? Rectangle.FromLTRB(2, 1, btn.Left - 1, _combo.Height - 1)
            : Rectangle.FromLTRB(Theme.Px(6, s), 1, btn.Left - 2, _combo.Height - 1);
        TextRenderer.DrawText(g, text, _combo.Font, textRect, _combo.Enabled ? _combo.ForeColor : Theme.TextLo, flags);

        using (var line = new SolidBrush(Theme.SpinBorder))
            g.FillRectangle(line, btn.Left, 1, Theme.Stroke(s), _combo.Height - 2);
        Theme.DrawFrame(g, _combo.Size, s);
        Theme.FillArrow(g, btn, up: false, _combo.Enabled, s);
    }

    private void PaintRounded(IntPtr hdc)
    {
        int w = _combo.Width, h = _combo.Height;
        // A screen-compatible buffer: GDI text drawn into an ARGB Bitmap leaves its glyph pixels transparent.
        using var buffer = BufferedGraphicsManager.Current.Allocate(hdc, new Rectangle(0, 0, w, h));
        var g = buffer.Graphics;
        g.Clear(_combo.Parent?.BackColor ?? Theme.Surface);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = Theme.ScaleOf(_combo);
        using (var path = Theme.RoundRect(new Rectangle(0, 0, w - 1, h - 1), Theme.Px(8, s)))
        using (var fill = new SolidBrush(Theme.SurfaceAlt))
            g.FillPath(fill, path);
        g.SmoothingMode = SmoothingMode.None;

        int arrowW = Theme.Px(26, s);
        var arrow = new Rectangle(w - arrowW, 0, arrowW - Theme.Px(4, s), h);
        string text = (_combo.SelectedIndex >= 0 ? _combo.GetItemText(_combo.Items[_combo.SelectedIndex]) : _combo.Text) ?? "";
        var textRect = Rectangle.FromLTRB(Theme.Px(10, s), 0, arrow.Left, h);
        TextRenderer.DrawText(g, text, _combo.Font, textRect, _combo.Enabled ? _combo.ForeColor : Theme.TextLo,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.Left);
        Theme.FillArrow(g, arrow, up: false, _combo.Enabled, s);
        buffer.Render(hdc);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_ERASEBKGND)
        {
            m.Result = (IntPtr)1;
            return;
        }
        if (m.Msg == WM_SIZE && _combo.DropDownStyle == ComboBoxStyle.DropDown)
        {
            base.WndProc(ref m);
            DropSelection();
            return;
        }
        if (m.Msg == WM_PAINT && _combo.IsHandleCreated && _combo.Width > 2 && _combo.Height > 2)
        {
            // Paint the closed DropDownList directly so Win32 never flashes system white/gray chrome first.
            BeginPaint(Handle, out var ps);
            try { PaintClosed(ps.hdc); }
            finally { EndPaint(Handle, ref ps); }
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }
}

/// <summary>Dark look for NumericUpDown: draws the border and the up / down buttons, which WinForms paints in system
/// colors, using BeginPaint on the spin buttons so Win32 never flashes light-gray buttons first.</summary>
internal sealed class DarkSpin : NativeWindow
{
    private const int WM_PAINT = 0x000F, WM_ERASEBKGND = 0x0014;

    [StructLayout(LayoutKind.Sequential)]
    private struct PAINTSTRUCT
    {
        public IntPtr hdc;
        public bool fErase;
        public int rcLeft, rcTop, rcRight, rcBottom;
        public bool fRestore;
        public bool fIncUpdate;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] rgbReserved;
    }

    [DllImport("user32.dll")] private static extern IntPtr BeginPaint(IntPtr hwnd, out PAINTSTRUCT lpPaint);
    [DllImport("user32.dll")] private static extern bool EndPaint(IntPtr hwnd, ref PAINTSTRUCT lpPaint);

    private readonly Control _target;
    private readonly NumericUpDown _box;
    private readonly bool _buttons;
    private readonly bool _flat;

    private DarkSpin(Control target, NumericUpDown box, bool buttons, bool flat)
    {
        _target = target;
        _box = box;
        _buttons = buttons;
        _flat = flat;
        // The handlers keep this instance alive for as long as the control.
        target.HandleCreated += (_, _) => AssignHandle(target.Handle);
        target.HandleDestroyed += (_, _) => ReleaseHandle();
        if (target.IsHandleCreated) AssignHandle(target.Handle);
    }

    /// <param name="flat">No border or button panel, only arrows on the box color; for a box hosted in a rounded card.</param>
    public static void Apply(NumericUpDown box, bool flat = false)
    {
        _ = new DarkSpin(box, box, buttons: false, flat);
        if (box.Controls.OfType<Control>().FirstOrDefault(c => c is not TextBox) is { } spin)
        {
            _ = new DarkSpin(spin, box, buttons: true, flat);
            box.EnabledChanged += (_, _) => spin.Invalidate();
        }
    }

    private void PaintButtons(IntPtr hdc)
    {
        using var g = Graphics.FromHdc(hdc);
        var r = _target.ClientRectangle;
        int half = r.Height / 2;
        float s = Theme.ScaleOf(_box);
        using (var bg = new SolidBrush(_flat ? _box.BackColor : Theme.SpinButton)) g.FillRectangle(bg, r);
        if (!_flat)
        {
            using var line = new SolidBrush(Theme.SpinBorder);
            g.FillRectangle(line, 0, 0, Theme.Stroke(s), r.Height);
            g.FillRectangle(line, 0, half, r.Width, Theme.Stroke(s));
        }
        Theme.FillArrow(g, new Rectangle(0, 0, r.Width, half), up: true, _box.Enabled, s);
        Theme.FillArrow(g, new Rectangle(0, half, r.Width, r.Height - half), up: false, _box.Enabled, s);
    }

    protected override void WndProc(ref Message m)
    {
        if (_buttons)
        {
            if (m.Msg == WM_ERASEBKGND)
            {
                m.Result = (IntPtr)1;
                return;
            }
            if (m.Msg == WM_PAINT && _target.IsHandleCreated && _target.Width > 1 && _target.Height > 1)
            {
                BeginPaint(Handle, out var ps);
                try { PaintButtons(ps.hdc); }
                finally { EndPaint(Handle, ref ps); }
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
            return;
        }

        base.WndProc(ref m);
        if (_flat || m.Msg != WM_PAINT || !_target.IsHandleCreated || _target.Width <= 1 || _target.Height <= 1) return;
        using var g = Graphics.FromHwnd(_target.Handle);
        Theme.DrawFrame(g, _target.Size, Theme.ScaleOf(_target));
    }
}
