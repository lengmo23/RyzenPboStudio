namespace RyzenPboStudio.CurveShaper;

internal sealed class CoverageClearDialog : Form
{
    private readonly Font _body, _heading;
    private readonly CheckBox? _all;
    internal bool AllCpus => _all?.Checked == true;

    internal CoverageClearDialog(string cpu, int count, int total, float scale)
    {
        Text = "清空压测覆盖历史";
        BackColor = Ink.Bg;
        ForeColor = Ink.Text;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        float f = Math.Max(1, scale);
        int S(int v) => (int)Math.Round(v * f);
        int buttons = count < total ? 210 : 170;
        ClientSize = new Size(S(492), S(buttons + 60));
        Font = _body = new Font("Microsoft YaHei UI", 14 * f, GraphicsUnit.Pixel);
        _heading = new Font("Microsoft YaHei UI", 19 * f, FontStyle.Bold, GraphicsUnit.Pixel);
        Label Line(int y, int height, string text, Color color)
        {
            var label = new Label
            {
                Text = text, Bounds = new(S(24), S(y), S(444), S(height)), ForeColor = color,
                AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(label);
            return label;
        }
        var title = Line(16, 35, "", Ink.Text);
        title.Font = _heading;
        var target = Line(53, 28, cpu, Ink.Blue);
        Line(89, 25, "将删除全部覆盖记录，包括导入和被筛选隐藏的记录。", Ink.Text);
        Line(114, 25, "调参、压测报告、运行日志和已导出的文件会保留。", Ink.Muted);
        Line(139, 23, "清空后无法撤销。", Ink.Red);
        void UpdateScope()
        {
            title.Text = $"确认清空 {(AllCpus ? total : count):N0} 条压测覆盖记录？";
            target.Text = AllCpus ? "全部处理器" : cpu;
        }
        if (count < total)
        {
            _all = new CheckBox
            {
                Text = $"同时清空其他处理器的 {total - count:N0} 条记录",
                Bounds = new(S(26), S(170), S(440), S(30)), ForeColor = Ink.Text, TabIndex = 2
            };
            _all.CheckedChanged += (_, _) => UpdateScope();
            Controls.Add(_all);
        }
        UpdateScope();
        var cancel = new CommandButton("取消", () => DialogResult = DialogResult.Cancel)
            { Bounds = new(S(250), S(buttons), S(96), S(38)), Factor = f, TabIndex = 0 };
        var clear = new CommandButton("确认清空", () => DialogResult = DialogResult.OK)
            { Bounds = new(S(354), S(buttons), S(114), S(38)), Factor = f, Primary = true, Destructive = true, TabIndex = 1 };
        Controls.AddRange([cancel, clear]);
        AcceptButton = CancelButton = cancel;
        ActiveControl = cancel;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) { _heading.Dispose(); _body.Dispose(); }
    }
}
