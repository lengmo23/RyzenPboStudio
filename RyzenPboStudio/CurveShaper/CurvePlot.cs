using System.Drawing.Drawing2D;
using static RyzenPboStudio.CurveShaper.Ink;

namespace RyzenPboStudio.CurveShaper;

internal enum PlotMode { Surface, Slice, Heat }

internal sealed class CurvePlot
{
    internal PlotMode Mode;
    private const float DefaultYaw = .43f, DefaultPitch = .76f;
    internal float Yaw = DefaultYaw, Pitch = DefaultPitch, Zoom = 1;
    internal PointF? Mouse;
    internal (double MHz, double Temp)? Probe { get; private set; }
    private RectangleF _area;
    private double _f0, _f1, _t0, _t1, _z0, _z1;
    private Axes _axes = null!;
    private int[] _grid = null!;
    private PointData _core = null!;
    private bool _extend;
    private float _cos, _sin, _height, _scaleX, _scaleY;
    private const float Depth = .64f;

    internal void Reset() { Yaw = DefaultYaw; Pitch = DefaultPitch; Zoom = 1; }
    internal void Rotate(float x, float y)
    {
        Yaw = (Yaw + x * .009f) % (2 * MathF.PI);
        Pitch = Math.Clamp(Pitch + y * .006f, .12f, 1.45f);
    }

    internal void Paint(Draw d, RectangleF bounds, PointData row, int[] grid, Axes axes, bool extend, Axes? compare)
    {
        _core = row;
        _grid = grid;
        _axes = axes;
        _extend = extend;
        Probe = null;
        _f0 = Math.Min(3000, Math.Min(axes.Frequencies[0], Math.Floor(F / 250) * 250));
        _f1 = Math.Max(6000, Math.Max(axes.Frequencies[^1] + 100, Math.Ceiling(F / 250) * 250));
        if (compare != null)
        {
            _f0 = Math.Min(_f0, compare.Frequencies[0]);
            _f1 = Math.Max(_f1, compare.Frequencies[^1] + 100);
        }
        _t0 = Math.Min(-5, Math.Min(axes.Temperatures[0], Math.Floor(T / 10) * 10));
        _t1 = Math.Max(100, Math.Max(axes.Temperatures[^1], Math.Ceiling(T / 10) * 10));
        // The extrema of a piecewise bilinear patch lie on the patch corners.
        // Include the optional extrapolated edge when choosing the plot scale.
        double zMin = grid.Min() + Co, zMax = grid.Max() + Co;
        foreach (double t in axes.Temperatures)
        {
            var z = Z(_f1, t);
            zMin = Math.Min(zMin, z);
            zMax = Math.Max(zMax, z);
        }
        if (compare != null)
        {
            var z = Z(_f1, T, compare);
            zMin = Math.Min(zMin, z);
            zMax = Math.Max(zMax, z);
        }
        double pad = Math.Max(1.5, (zMax - zMin) * .10);
        _z0 = Math.Floor(zMin - pad);
        _z1 = Math.Ceiling(zMax + pad);
        var saved = d.G.Save();
        d.G.SetClip(bounds);
        _area = RectangleF.FromLTRB(bounds.X + 55, bounds.Y + 14, bounds.Right - 43, bounds.Bottom - 32);
        if (Mode == PlotMode.Surface) Surface(d);
        else Flat(d, compare);

        if (Probe is { } probe && Mouse is PointF m)
        {
            float x = Math.Clamp(m.X + 12, bounds.Left + 4, bounds.Right - 190);
            float y = m.Y < bounds.Top + 58 ? m.Y + 14 : m.Y - 55;
            d.Box(new(x, y, 185, 49), Color.FromArgb(244, Bg), 6, Edge);
            d.Text($"{probe.MHz:0} MHz   ·   {probe.Temp:0.0} °C", x + 8, y + 3, 170, 20, Text, 13, false, 0, true);
            d.Text($"等效 CO   {CurveModel.Signed(Z(probe.MHz, probe.Temp))}", x + 8, y + 22, 170, 22, Blue, 14, true);
        }
        d.G.Restore(saved);
    }

    private int Co => _core.Co!.Value;
    private double F => _core.MHz!.Value;
    private double T => _core.Temperature!.Value;
    private double Z(double f, double t, Axes? axes = null) =>
        CurveModel.At(axes ?? _axes, _grid, Co, f, t, _extend).Equivalent;
    private float X(double f) => (float)((f - _f0) / (_f1 - _f0));
    private float Y(double t) => (float)((t - _t0) / (_t1 - _t0));
    private float H(double z) => (float)((z - _z0) / (_z1 - _z0));
    private static readonly Color[] Ramp =
    [
        Color.FromArgb(38, 58, 139), Color.FromArgb(42, 106, 203), Color.FromArgb(26, 179, 221),
        Color.FromArgb(72, 214, 175), Color.FromArgb(242, 217, 111), Color.FromArgb(253, 131, 80)
    ];
    internal static Color Shade(float v)
    {
        float a = Math.Clamp(v, 0, 1) * (Ramp.Length - 1);
        int i = Math.Min(Ramp.Length - 2, (int)a);
        return Mix(Ramp[i], Ramp[i + 1], a - i);
    }

    private float Distance(float x, float y) => _sin * (x - .5f) + _cos * (y - .5f) * Depth;
    private PointF Project(float x, float y, float z) =>
        new(_area.Left + .5f * _area.Width + _scaleX * (_cos * (x - .5f) - _sin * Depth * (y - .5f)),
            _area.Top + .5f * _area.Height - _scaleY * (MathF.Sin(Pitch) * Distance(x, y) + _height * (z - .5f)));
    // Look from the high temperature edge so a falling CS curve faces the viewer.
    private PointF Map(double f, double t) => Project(X(f), 1 - Y(t), H(Z(f, t)));
    private static void Connect(Draw d, PointF a, PointF b, Color color, float w = 1, bool dash = false) =>
        d.Line(a.X, a.Y, b.X, b.Y, color, w, dash);

    private static double[] Mesh(double lo, double hi, int count, double[] knots) =>
        Enumerable.Range(0, count + 1).Select(i => lo + i * (hi - lo) / count)
            .Concat(knots).Distinct().Order().ToArray();

    private void Surface(Draw d)
    {
        _cos = MathF.Cos(Yaw);
        _sin = MathF.Sin(Yaw);
        _height = .52f * MathF.Cos(Pitch);
        _scaleX = Zoom * _area.Width / (Math.Abs(_cos) + Depth * Math.Abs(_sin));
        _scaleY = Zoom * _area.Height / (_height + MathF.Sin(Pitch) * (Math.Abs(_sin) + Depth * Math.Abs(_cos)));
        float frontY = _cos >= 0 ? 0 : 1, frontX = _sin >= 0 ? 0 : 1;
        float farY = 1 - frontY, farX = 1 - frontX;
        float leftX = _cos >= 0 ? 0 : 1;
        float leftY = _sin >= 0 ? 1 : 0;
        for (int i = 0; i <= 4; i++)
        {
            float z = i / 4f;
            Connect(d, Project(0, farY, z), Project(1, farY, z), Edge);
            Connect(d, Project(farX, 0, z), Project(farX, 1, z), Edge);
            var p = Project(leftX, leftY, z);
            d.Text($"{_z0 + z * (_z1 - _z0):0.#}", p.X - 54, p.Y - 10, 48, 20, Muted, 12, false, 2, true);
        }
        foreach (float x in new float[] { 0, 1 })
        foreach (float y in new float[] { 0, 1 })
            if (x == farX || y == farY) Connect(d, Project(x, y, 0), Project(x, y, 1), Edge);
        for (int i = 0; i <= 6; i++)
        {
            float u = i / 6f;
            Connect(d, Project(u, 0, 0), Project(u, 1, 0), Edge);
            Connect(d, Project(0, u, 0), Project(1, u, 0), Edge);
            var p = Project(u, frontY, 0);
            if (Math.Abs(_cos) > .38 || i % 3 == 0)
                d.Text($"{_f0 + u * (_f1 - _f0):0}", p.X - 29, p.Y + 4, 58, 19, Muted, 12, false, 1, true);
        }
        foreach (var temp in _axes.Temperatures)
        {
            float y = 1 - Y(temp);
            if (Math.Abs(y - frontY) < .10f) continue;
            var p = Project(frontX, y, 0);
            d.Text($"{temp:0}°", p.X + (_sin >= 0 ? -40 : 4), p.Y + 4, 40, 18, Muted, 12, false, 1, true);
        }

        var fs = Mesh(_f0, _f1, 104, _axes.Frequencies);
        var ts = Mesh(_t0, _t1, 48, _axes.Temperatures);
        // Back to front in both monotonically ordered coordinates. No 3D dependencies.
        var old = d.G.SmoothingMode;
        d.G.SmoothingMode = SmoothingMode.None;
        using var brush = new SolidBrush(Blue);
        var tile = new PointF[4];
        for (int a = 0; a < fs.Length - 1; a++)
        for (int b = 0; b < ts.Length - 1; b++)
        {
            int i = _sin >= 0 ? fs.Length - a - 2 : a, j = _cos >= 0 ? b : ts.Length - b - 2;
            double x = fs[i], x1 = fs[i + 1], y = ts[j], y1 = ts[j + 1];
            tile[0] = Map(x, y); tile[1] = Map(x1, y);
            tile[2] = Map(x1, y1); tile[3] = Map(x, y1);
            brush.Color = Shade(H(Z((x + x1) / 2, (y + y1) / 2)));
            d.G.FillPolygon(brush, tile);
            if (Mouse is { } m && InQuad(m, tile, out float u, out float v))
                Probe = (x + (x1 - x) * u, y + (y1 - y) * v);
        }
        d.G.SmoothingMode = old;
        var fine = Color.FromArgb(58, Bg);
        var knot = Color.FromArgb(113, Bg);
        void AlongF(double t, Color c, float width)
        {
            for (int i = 1; i < fs.Length; i++) Connect(d, Map(fs[i - 1], t), Map(fs[i], t), c, width);
        }
        void AlongT(double f, Color c, float width)
        {
            for (int i = 1; i < ts.Length; i++) Connect(d, Map(f, ts[i - 1]), Map(f, ts[i]), c, width);
        }
        const int frequencyDivisions = 32, temperatureDivisions = 16;
        for (int i = 0; i <= frequencyDivisions; i++) AlongT(_f0 + (_f1 - _f0) * i / frequencyDivisions, fine, .8f);
        for (int i = 0; i <= temperatureDivisions; i++) AlongF(_t0 + (_t1 - _t0) * i / temperatureDivisions, fine, .8f);
        foreach (var f in _axes.Frequencies) AlongT(f, knot, 1.2f);
        foreach (var t in _axes.Temperatures) AlongF(t, knot, 1.2f);
        foreach (var f in _axes.Frequencies)
        foreach (var t in _axes.Temperatures)
        {
            var q = Map(f, t);
            d.Dot(q.X, q.Y, 2.2f, Color.FromArgb(182, Text));
        }
        AlongF(T, Color.FromArgb(110, Bg), 4);
        AlongF(T, Color.White, 2);
        AlongT(F, Color.FromArgb(176, Text), 1.4f);
        var pin = Map(F, T);
        Connect(d, pin, Project(X(F), 1 - Y(T), 0), Text, 1, true);
        Pin(d, pin);
    }

    // Barycentric hit test on the two triangles of a projected mesh cell.
    private static bool InQuad(PointF m, PointF[] p, out float u, out float v)
    {
        u = v = 0;
        for (int k = 0; k < 2; k++)
        {
            var a = p[2 * k];
            float bx = p[1].X - a.X, by = p[1].Y - a.Y, cx = p[3].X - a.X, cy = p[3].Y - a.Y;
            float det = bx * cy - by * cx;
            if (Math.Abs(det) < .001) continue;
            float s = ((m.X - a.X) * cy - (m.Y - a.Y) * cx) / det;
            float t = ((m.Y - a.Y) * bx - (m.X - a.X) * by) / det;
            if (s < 0 || t < 0 || s + t > 1) continue;
            u = k == 0 ? s : 1 - t;
            v = k == 0 ? t : 1 - s;
            return true;
        }
        return false;
    }

    private void Flat(Draw d, Axes? other)
    {
        bool heat = Mode == PlotMode.Heat;
        float Px(double f) => _area.Left + X(f) * _area.Width;
        float Py(double t) => _area.Bottom - (heat ? Y(t) : H(t)) * _area.Height;
        if (heat)
        {
            using var brush = new SolidBrush(Blue);
            var old = d.G.SmoothingMode;
            d.G.SmoothingMode = SmoothingMode.None;
            for (int i = 0; i < 120; i++)
            for (int j = 0; j < 60; j++)
            {
                double f = _f0 + (i + .5) / 120 * (_f1 - _f0), t = _t0 + (j + .5) / 60 * (_t1 - _t0);
                brush.Color = Shade(H(Z(f, t)));
                d.G.FillRectangle(brush, _area.Left + _area.Width * i / 120, _area.Bottom - _area.Height * (j + 1) / 60,
                    _area.Width / 120 + .6f, _area.Height / 60 + .6f);
            }
            d.G.SmoothingMode = old;
        }
        for (int i = 0; i <= 5; i++)
        {
            float y = _area.Bottom - _area.Height * i / 5;
            double z = heat ? _t0 + i * (_t1 - _t0) / 5 : _z0 + i * (_z1 - _z0) / 5;
            d.Line(_area.Left, y, _area.Right, y, heat ? Color.FromArgb(60, Bg) : Edge);
            d.Text($"{z:0.#}" + (heat ? "°" : ""), _area.Left - 53, y - 12, 45, 24, Muted, 13, false, 2, true);
        }
        for (int i = 0; i <= 6; i++)
        {
            double f = _f0 + i * (_f1 - _f0) / 6;
            d.Text($"{f:0}", Px(f) - 32, _area.Bottom + 5, 64, 22, Muted, 13, false, 1, true);
        }
        foreach (double f in _axes.Frequencies)
            d.Line(Px(f), _area.Top, Px(f), _area.Bottom, Color.FromArgb(105, Muted), 1, true);
        void Trace(Axes ax, Color c, bool dashed)
        {
            var nodes = Mesh(_f0, _f1, 1, ax.Frequencies);
            for (int i = 1; i < nodes.Length; i++)
                d.Line(Px(nodes[i - 1]), Py(Z(nodes[i - 1], T, ax)), Px(nodes[i]), Py(Z(nodes[i], T, ax)), c, 2.6f, dashed);
            foreach (double f in ax.Frequencies)
            {
                d.Dot(Px(f), Py(Z(f, T, ax)), 4, c);
                d.Dot(Px(f), Py(Z(f, T, ax)), 2, Ink.Card);
            }
        }
        if (!heat)
        {
            if (other != null) Trace(other, Chip(_core.Ccd + 1), true);
            Trace(_axes, Chip(_core.Ccd), false);
        }
        else foreach (double t in _axes.Temperatures)
            d.Line(_area.Left, Py(t), _area.Right, Py(t), Color.FromArgb(130, Bg), 1, true);
        var pin = new PointF(Px(F), Py(heat ? T : Z(F, T)));
        d.Line(pin.X, _area.Top, pin.X, _area.Bottom, Text, 1, true);
        d.Line(_area.Left, pin.Y, _area.Right, pin.Y, Text, 1, true);
        Pin(d, pin);
        if (Mouse is PointF m && _area.Contains(m))
            Probe = (_f0 + (m.X - _area.Left) / _area.Width * (_f1 - _f0),
                heat ? _t0 + (_area.Bottom - m.Y) / _area.Height * (_t1 - _t0) : T);
    }

    private void Pin(Draw d, PointF p)
    {
        var c = Chip(_core.Ccd);
        d.Dot(p.X, p.Y, 10, Color.FromArgb(95, Bg));
        d.Dot(p.X, p.Y, 6.5f, Color.White);
        d.Dot(p.X, p.Y, 4, Bg);
        d.Dot(p.X, p.Y, 2.6f, c);
        float px = Math.Clamp(p.X - 38, _area.Left - 30, _area.Right - 48);
        float py = p.Y < _area.Top + 22 ? p.Y + 13 : p.Y - 41;
        d.Box(new(px, py, 76, 28), Bg, 6, c);
        d.Text(CurveModel.Signed(Z(F, T)), px, py, 76, 28, c, 15, true, 1, true);
    }
}
