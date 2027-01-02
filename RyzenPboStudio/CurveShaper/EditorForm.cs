namespace RyzenPboStudio.CurveShaper;

// A working copy. Neither cancelling nor accepting calls into the hardware adapter.
internal sealed class EditorForm : Form
{
    private readonly PreviewInput[] _freq = new PreviewInput[5], _temp = new PreviewInput[3], _cs = new PreviewInput[15];
    private readonly Label _result, _hint, _compare;
    private readonly CheckBox _extrapolate, _candidate;
    private readonly CommandButton _accept;
    private readonly float _scale;
    private readonly Scenario _scenario;
    private readonly PointData _point;
    private readonly bool _offline;
    private bool _ready;
    private string? _preset;
    public bool UseCandidate => _candidate.Checked;

    public EditorForm(Scenario scenario, PointData point, bool offline, bool offerPm, bool useCandidate, float scale)
    {
        _scenario = scenario;
        _point = point;
        _offline = offline;
        _scale = scale;
        var ax = scenario.Models[point.Ccd];
        Text = offline ? "离线试算 · 编辑锚点和 CS" : "实时监控 · 估算模型";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = MaximizeBox = MinimizeBox = false;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Ink.Card;
        ForeColor = Ink.Text;
        ClientSize = new Size(S(758), S(583));

        Caption($"CCD {point.Ccd}   /   频率与温度锚点", 24, 11, 395, 40, 19, Ink.Chip(point.Ccd), true);
        Caption(offline ? "CS 偏移 · 所有 CCD 共用" : "CS 读回 · 只读", 420, 11, 320, 40, 18, Ink.Text, true);
        Caption("参考频率  MHz", 24, 57, 176, 23);
        Caption("温度  °C", 214, 57, 135, 23);
        for (int k = 0; k < 5; k++)
        {
            Caption(Axes.Bands[k], 24, 88 + k * 41, 62, 29, 14, Ink.Text);
            _freq[k] = Number(86, 88 + k * 41, 98, 100, 10000, ax.Frequencies[k], 25);
        }
        for (int k = 0; k < 3; k++)
        {
            Caption(Axes.Zones[k], 214, 88 + k * 41, 50, 29, 14, Ink.Text);
            _temp[k] = Number(268, 88 + k * 41, 91, -100, 150, ax.Temperatures[k], 1);
            Caption(Axes.Zones[k], 468 + k * 89, 57, 82, 23, 13, Ink.Muted, false, ContentAlignment.MiddleCenter);
        }
        ButtonAt("0 / 30 / 60", 214, 211, 145, 32, () => SetTemps(Axes.ArticleTemps));
        ButtonAt("−5 / 50 / 90", 214, 251, 145, 32, () => SetTemps(Axes.AlternateTemps));
        for (int i = 0; i < 5; i++)
        {
            Caption(Axes.Bands[i], 412, 88 + i * 41, 55, 29, 14, Ink.Text);
            for (int j = 0; j < 3; j++)
            {
                int index = i * 3 + j;
                int x = 468 + j * 89, y = 88 + i * 41;
                var value = scenario.Frame.Grid?[index];
                if (offline)
                    _cs[index] = Number(x, y, 81, Math.Min(-50, value ?? 0), Math.Max(30, value ?? 0), value ?? 0, 1);
                else
                    Caption(CurveModel.Signed(value, 0), x, y, 81, 29, 16, Ink.Blue, true, ContentAlignment.MiddleCenter)
                        .BackColor = Ink.Field;
            }
        }

        _extrapolate = Check("高于 Max 时线性外推（全部 CCD）", 24, 301, 351, scenario.Extend);
        _candidate = Check("优先使用 PM 逐核候选温度", 411, 301, 330, useCandidate);
        _candidate.Visible = !offline && offerPm;
        if (offline)
            ButtonAt("CS 全部归零", 568, 300, 160, 33, () => { foreach (var n in _cs) n.Value = 0; });
        _result = Caption("", 24, 345, 711, 36, 17, Ink.Text, true);
        _compare = Caption("", 24, 382, 709, 30, 14, Ink.Blue, true);
        _hint = Caption("", 24, 413, 709, 29, 13, Ink.Muted);
        Caption("0 / 30 / 60 来自复读坤文章，−5 / 50 / 90 来自 SkatterBencher。两组均为候选参数。", 24, 444, 713, 24, 13);
        Caption("频率以 100 MHz 外频为基准。温度和低频越界时固定在端点。所有修改仅用于本窗口计算。", 24, 471, 712, 24, 13);
        ButtonAt("恢复型号预设", 24, 519, 145, 39, () =>
        {
            var model = Axes.For(scenario.Frame.Cpu, point.Ccd);
            for (int k = 0; k < 5; k++) _freq[k].Value = (decimal)model.Frequencies[k];
            SetTemps(model.Temperatures);
            _preset = model.Origin;
            Preview();
        });
        CancelButton = ButtonAt("取消", 516, 519, 87, 39, () => DialogResult = DialogResult.Cancel);
        _accept = ButtonAt("用于估算", 614, 519, 117, 39, Accept);
        _accept.Primary = true;
        AcceptButton = _accept;
        _ready = true;
        Preview();
    }

    private void SetTemps(double[] t)
    {
        for (int i = 0; i < 3; i++) _temp[i].Value = (decimal)t[i];
    }
    private Axes Values()
    {
        var f = _freq.Select(n => n.Draft is decimal v ? (double)v : double.NaN).ToArray();
        var t = _temp.Select(n => n.Draft is decimal v ? (double)v : double.NaN).ToArray();
        var previous = _scenario.Models[_point.Ccd];
        var origin = _preset ?? (previous.Origin != Axes.Generic && f.SequenceEqual(previous.Frequencies) &&
            t.SequenceEqual(previous.Temperatures) ? previous.Origin : Axes.Manual);
        return new(f, t, origin == Axes.Generic ? Axes.Manual : origin);
    }
    private int[]? Cells => _offline ? _cs.All(n => n.Draft.HasValue) ? _cs.Select(n => (int)n.Draft!.Value).ToArray() : null : _scenario.Frame.Grid;
    private void Preview()
    {
        if (!_ready) return;
        var model = Values();
        _accept.Enabled = model.Valid && (!_offline || Cells != null);
        var val = model.Valid ? _point.Evaluate(model, Cells, _extrapolate.Checked, true) : null;
        var pair = model.Valid ? _point.Compare(model, Cells, _extrapolate.Checked) : default;
        _compare.Text = $"同工作点等效 CO      0 / 30 / 60    {CurveModel.Signed(pair.Article)}       −5 / 50 / 90    {CurveModel.Signed(pair.Alternate)}       温标差    {CurveModel.Signed(pair.Delta)}";
        _result.Text = $"C{_point.Core:00}   ·   {_point.MHz:0} MHz   /   {_point.Temperature:0.0} °C       CS   {CurveModel.Signed(val?.Cs)}       等效 CO   {CurveModel.Signed(val?.Equivalent)}";
        _hint.ForeColor = !_accept.Enabled ? Ink.Red : Ink.Gold;
        _hint.Text = !model.Valid ? "频率和温度锚点均须从上至下递增，间距至少为 1。" :
            !_accept.Enabled ? "请输入完整的 CS 整数偏移。" :
            _scenario.Models[_point.Ccd].Origin == Axes.Generic ? "未收录此型号。请核对频率和温度，确认后作为手动参数用于估算。" :
            $"锚点来源  {model.Origin}    ·    预览使用打开窗口时的工作点，估算值不代表实际电压。";
    }
    private void Accept()
    {
        if (!Values().Valid || (_offline && Cells == null)) return;
        _scenario.Models[_point.Ccd] = Values();
        _scenario.Extend = _extrapolate.Checked;
        if (_offline) _scenario.Update(_scenario.Frame with { Grid = Cells });
        DialogResult = DialogResult.OK;
    }
    private int S(int v) => (int)Math.Round(v * _scale);
    private T Add<T>(T c, int x, int y, int w, int h) where T : Control
    {
        c.SetBounds(S(x), S(y), S(w), S(h));
        Controls.Add(c);
        return c;
    }
    private Font Face(int size, bool bold = false) =>
        new("Microsoft YaHei UI", size * _scale, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    private Label Caption(string text, int x, int y, int w, int h, int size = 13, Color? color = null, bool bold = false,
        ContentAlignment align = ContentAlignment.MiddleLeft) =>
        Add(new Label { Text = text, ForeColor = color ?? Ink.Muted, TextAlign = align, Font = Face(size, bold), AutoEllipsis = true }, x, y, w, h);
    private PreviewInput Number(int x, int y, int w, int min, int max, double v, int step)
    {
        var n = Add(new PreviewInput
        {
            Minimum = min, Maximum = max, Value = (decimal)v, Increment = step, Font = Face(16),
            BackColor = Ink.Field, ForeColor = Ink.Text, BorderStyle = BorderStyle.FixedSingle, TextAlign = HorizontalAlignment.Center
        }, x, y, w, 29);
        n.Observe(() => { _preset = null; Preview(); });
        return n;
    }
    private CheckBox Check(string name, int x, int y, int w, bool value)
    {
        var c = Add(new CheckBox { Text = name, Font = Face(14), Checked = value }, x, y, w, 32);
        c.CheckedChanged += (_, _) => Preview();
        return c;
    }
    private CommandButton ButtonAt(string text, int x, int y, int w, int h, Action click) =>
        Add(new CommandButton(text, click) { BackColor = Ink.Card, Factor = _scale }, x, y, w, h);
}
