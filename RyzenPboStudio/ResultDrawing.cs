using System.Drawing.Drawing2D;

namespace RyzenPboStudio;

/// <summary>Both result plots use the same slot numbers, including gaps left by disabled cores.</summary>
internal sealed record ResultCore(int Slot, int Ccd, int Rank, int Medal)
{
    public int? RankNumber => Rank > 0 ? Rank : null;
    public string? RankLabel => Rank > 0 ? SingleCoreBoost.RankLabel(Rank) : null;
    public string? MedalName => Medal switch { 1 => "gold", 2 => "silver", _ => null };

    public static ResultCore[] Layout(IEnumerable<int> enabled, int perCcd, IReadOnlyList<uint> perf)
    {
        uint Score(int s) => s < perf.Count ? perf[s] : 0;
        var slots = enabled.Order().ToArray();
        var ranked = slots.Where(s => Score(s) > 0).OrderByDescending(Score).ThenBy(s => s).ToList();
        if (slots.Select(Score).Distinct().Count() <= 1) ranked.Clear();
        var result = new List<ResultCore>();
        foreach (var group in slots.GroupBy(s => s / perCcd))
        {
            var local = ranked.Where(group.Contains).ToList();
            if (local.Select(Score).Distinct().Count() <= 1) local.Clear();
            foreach (int s in group)
                result.Add(new(s, group.Key, local.IndexOf(s) + 1, ranked.IndexOf(s) switch { 0 => 1, 1 => 2, _ => 0 }));
        }
        return result.ToArray();
    }
}

/// <summary>Draw in design coordinates, deriving both position and font scale from the current client rectangle.</summary>
internal sealed class ResultDrawing : IDisposable
{
    private readonly Graphics _g;
    private readonly float _sx, _sy, _scale;
    private readonly Dictionary<(int Size, bool Bold), Font> _fonts = new();
    internal static readonly Color Green = Color.FromArgb(72, 218, 149);
    internal static readonly Color Amber = Color.FromArgb(254, 180, 65);

    public ResultDrawing(Graphics g, Size client, int width, int height)
    {
        _g = g;
        _sx = client.Width / (float)width;
        _sy = client.Height / (float)height;
        _scale = Math.Min(_sx, _sy);
        g.SmoothingMode = SmoothingMode.AntiAlias;
    }

    public void Dispose()
    {
        foreach (var font in _fonts.Values) font.Dispose();
    }

    private Font FontAt(int px, bool bold)
    {
        if (!_fonts.TryGetValue((px, bold), out var f))
            _fonts[(px, bold)] = f = new Font(Theme.FontFamily, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        return f;
    }

    public void Text(string text, float x, float y, float width, float size, Color color, bool bold = false,
                     HorizontalAlignment align = HorizontalAlignment.Center)
    {
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                    (align == HorizontalAlignment.Center ? TextFormatFlags.HorizontalCenter :
                     align == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left);
        float left = align == HorizontalAlignment.Center ? x - width / 2 : align == HorizontalAlignment.Right ? x - width : x;
        var r = Rectangle.Round(new RectangleF(left * _sx, (y - 13) * _sy, width * _sx, 26 * _sy));
        int px = Math.Max(1, (int)Math.Round(_scale * size));
        var font = FontAt(px, bold);
        int measured = TextRenderer.MeasureText(_g, text, font, Size.Empty, flags & ~TextFormatFlags.EndEllipsis).Width;
        if (measured > r.Width) font = FontAt(Math.Max((int)Math.Ceiling(10 * _scale), px * r.Width / measured), bold);
        TextRenderer.DrawText(_g, text, font, r, color, flags);
    }

    public void Line(float x, float y, float x2, float y2, Color color, float thickness = 1, bool dash = false)
    {
        using var pen = new Pen(color, Math.Max(1, thickness * _scale));
        if (dash) pen.DashStyle = DashStyle.Dash;
        _g.DrawLine(pen, x * _sx, y * _sy, x2 * _sx, y2 * _sy);
    }

    public void Box(float x, float y, float w, float h, Color fill, int radius = 0, Color? border = null)
    {
        var r = Rectangle.Round(new RectangleF(x * _sx, y * _sy, w * _sx, h * _sy));
        if (r.Width <= 0 || r.Height <= 0) return;
        using var brush = new SolidBrush(fill);
        if (radius == 0) { _g.FillRectangle(brush, r); return; }
        using var shape = Theme.RoundRect(r, Theme.Px(radius, _scale));
        _g.FillPath(brush, shape);
        if (border is not { } color) return;
        using var pen = new Pen(color, Theme.Stroke(_scale));
        _g.DrawPath(pen, shape);
    }

    public void Dot(float x, float y, Color color, Color? inside = null)
    {
        float r = 4 * _scale;
        var rect = new RectangleF(x * _sx - r, y * _sy - r, 2 * r, 2 * r);
        using var brush = new SolidBrush(inside ?? color);
        _g.FillEllipse(brush, rect);
        if (!inside.HasValue) return;
        using var pen = new Pen(color, Math.Max(1, 1.7f * _scale));
        _g.DrawEllipse(pen, rect);
    }

    public void Core(ResultCore core, float x, float y, bool selected = false)
    {
        if (core.Medal != 0)
            Text(core.Medal == 1 ? "★" : "✦", x - 25, y, 17, 13, core.Medal == 1 ? Theme.Gold : Theme.Silver, true);
        Text($"C{core.Slot:00}", x, y, 40, 13, selected ? Theme.Telemetry : Theme.TextHi, true);
    }
}
