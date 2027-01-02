using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace RyzenPboStudio.CurveShaper;

// NumericUpDown.Value is committed on validation and reading it mid-edit can
// reformat the text under the caret. Observe the edit buffer for live previews.
internal sealed class PreviewInput : NumericUpDown
{
    public decimal? Draft
    {
        get
        {
            if (!decimal.TryParse(Text, System.Globalization.NumberStyles.AllowLeadingSign |
                    System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.CurrentCulture, out var value) ||
                value < Minimum || value > Maximum || decimal.Round(value, DecimalPlaces) != value) return null;
            return value;
        }
    }
    public void Observe(Action refresh)
    {
        Controls.OfType<TextBox>().Single().TextChanged += (_, _) => refresh();
        Enter += (_, _) => Select(0, Text.Length);
    }
}

internal static class Ink
{
    public static readonly Color Bg = Color.FromArgb(12, 17, 24), Card = Color.FromArgb(20, 28, 39),
        Field = Color.FromArgb(29, 40, 54), Edge = Color.FromArgb(45, 58, 74), Muted = Color.FromArgb(150, 169, 190),
        Text = Color.FromArgb(234, 241, 250), Blue = Color.FromArgb(76, 204, 255), Gold = Color.FromArgb(255, 190, 93),
        Green = Color.FromArgb(74, 222, 165), Red = Color.FromArgb(255, 130, 125);
    public static Color Chip(int index) => index % 2 == 0 ? Blue : Gold;
    public static Color Mix(Color a, Color b, double t) =>
        Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
}

internal sealed class Draw(Graphics g) : IDisposable
{
    private readonly Dictionary<(float, bool, bool), Font> _fonts = [];
    private readonly StringFormat _format = new()
    {
        FormatFlags = StringFormatFlags.NoWrap,
        LineAlignment = StringAlignment.Center,
        Trimming = StringTrimming.EllipsisCharacter
    };
    public Graphics G => g;
    public void Prepare()
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    }
    public void Text(string s, float x, float y, float w, float h, Color color, float size = 14,
        bool bold = false, int align = 0, bool digits = false)
    {
        if (w <= 0 || h <= 0 || s.Length == 0) return;
        var key = (size, bold, digits);
        if (!_fonts.TryGetValue(key, out var font))
            _fonts[key] = font = new Font(digits ? "Segoe UI" : "Microsoft YaHei UI", size,
                bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        _format.Alignment = (StringAlignment)align;
        using var brush = new SolidBrush(color);
        g.DrawString(s, font, brush, new RectangleF(x, y, w, h), _format);
    }
    public void Line(float x1, float y1, float x2, float y2, Color color, float width = 1, bool dashed = false)
    {
        using var p = new Pen(color, width);
        if (dashed) p.DashStyle = DashStyle.Dash;
        g.DrawLine(p, x1, y1, x2, y2);
    }
    public void Dot(float x, float y, float radius, Color color)
    {
        using var b = new SolidBrush(color);
        g.FillEllipse(b, x - radius, y - radius, radius * 2, radius * 2);
    }
    public void Box(RectangleF r, Color color, float radius = 8, Color? edge = null)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        using var path = new GraphicsPath();
        float d = Math.Min(2 * radius, Math.Min(r.Width, r.Height));
        if (d > 0)
        {
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
        }
        else path.AddRectangle(r);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
        if (edge is Color c)
        {
            using var pen = new Pen(c);
            g.DrawPath(pen, path);
        }
    }
    public void Dispose()
    {
        foreach (var f in _fonts.Values) f.Dispose();
        _format.Dispose();
    }
}

internal sealed class CommandButton : Button
{
    public bool Active { get; set; }
    public bool Primary { get; set; }
    public bool Destructive { get; set; }
    public float Factor { get; set; } = 1;
    public float TextSize { get; set; } = 14;
    private bool _hover;
    public CommandButton(string label, Action onClick)
    {
        Text = label;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        UseVisualStyleBackColor = false;
        DoubleBuffered = true;
        BackColor = Ink.Bg;
        Click += (_, _) => onClick();
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.ScaleTransform(Factor, Factor);
        using var d = new Draw(g);
        d.Prepare();
        float w = Width / Factor, h = Height / Factor;
        var fill = Primary ? (Destructive ? Ink.Red : Ink.Blue) : Active ? Ink.Mix(Ink.Card, Ink.Blue, .16) : Ink.Field;
        if (Destructive && !Primary && Enabled) fill = Ink.Mix(Ink.Card, Ink.Red, _hover ? .15 : .07);
        if (_hover && Enabled) fill = Ink.Mix(fill, Ink.Text, .09);
        d.Box(new(1, 1, w - 2, h - 2), fill, 6, Focused && ShowFocusCues ? Ink.Text : Active ? Ink.Blue : null);
        d.Text(Text, 0, 0, w, h, !Enabled ? Ink.Muted : Primary ? Ink.Bg : Destructive ? Ink.Red : Active ? Ink.Blue : Ink.Text,
            TextSize, Primary || Active, 1);
    }
}
