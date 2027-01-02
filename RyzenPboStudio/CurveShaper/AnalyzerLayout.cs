namespace RyzenPboStudio.CurveShaper;

internal sealed partial class AnalyzerForm
{
    private const int BodyTop = 210, Header = 44, MaxRows = 16;
    private int Capacity => Math.Max(1, (int)((_table.Height - Header - 8) / _rowHeight + .001));
    private void Reflow()
    {
        if (!_ready || ClientSize.Width < 100 || ClientSize.Height < 100) return;
        var previous = _scale;
        _scale = Math.Min(DeviceDpi / 96f, Math.Min(ClientSize.Width / 1190f, ClientSize.Height / 750f));
        _w = ClientSize.Width / _scale;
        _h = ClientSize.Height / _scale;
        float lw = Math.Max(484, _w * .414f);
        _table = new RectangleF(20, BodyTop, lw, _h - BodyTop - 40);
        _rowHeight = Math.Min(50, (_table.Height - Header - 8) / MaxRows);
        _chart = new RectangleF(_table.Right + 12, BodyTop, _w - _table.Right - 32, _table.Height - 201);
        _details = new RectangleF(_chart.Left, _chart.Bottom + 12, _chart.Width, 189);
        _graph = new RectangleF(_chart.Left + 10, BodyTop + 49, _chart.Width - 20, _chart.Height - 80);
        int S(float v) => (int)Math.Round(v * _scale);
        void Place(CommandButton button, float x, float y, float w, bool show = true, bool active = false, bool inCard = false)
        {
            button.Visible = show;
            if (!show) return;
            button.Active = active;
            button.BackColor = inCard ? Ink.Card : Ink.Bg;
            button.Factor = _scale;
            button.TextSize = inCard ? 13 : 14;
            button.SetBounds(S(x), S(y), S(w), S(inCard ? 30 : 36));
            button.Invalidate();
        }
        Place(_liveTab, 20, 60, 99, true, !_offline);
        Place(_labTab, 122, 60, 99, true, _offline);
        Place(_coverageButton, _w - 391, 12, 149, true, _coverage.Busy);
        _coverageButton.Text = _coverage.Busy ? "压测覆盖 · 记录中" : "压测覆盖";
        _pause.Text = _paused ? "继续" : "暂停";
        Place(_pause, _w - 428, 60, 74, !_offline);
        _pause.Enabled = _live != null;
        Place(_refresh, _w - 349, 60, 98, !_offline);
        Place(_record, 19, _h - 36, 149, !_offline && _live != null);
        _record.Height = S(32);
        _record.TextSize = 12;
        _record.Enabled = _history.Count > 0;
        Place(_reseed, _w - 494, 60, 94, _offline);
        Place(_load, _w - 395, 60, 66, _offline);
        Place(_save, _w - 324, 60, 66, _offline);
        Place(_export, _w - 246, 60, 105);
        _edit.Text = _offline ? "编辑 CS" : "模型参数";
        Place(_edit, _w - 136, 60, 116);
        _export.Enabled = _edit.Enabled = Current != null;
        for (int i = 0; i < _modes.Length; i++)
            Place(_modes[i], _chart.X + 13 + 86 * i, BodyTop + 10, 83, Current != null, i == (int)_plot.Mode, true);
        Place(_reset, _chart.Right - 67, BodyTop + 10, 54, Current != null && _plot.Mode == PlotMode.Surface, false, true);

        void Number(NumericUpDown n, int x, int width)
        {
            if (previous != _scale || n.Font.Unit != GraphicsUnit.Pixel)
                n.Font = new Font("Segoe UI", _scale * 16, FontStyle.Bold, GraphicsUnit.Pixel);
            n.SetBounds(S(x), S(78) - n.PreferredHeight / 2, S(width), n.PreferredHeight);
            n.Visible = _offline;
        }
        Number(_f, 290, 99); Number(_t, 445, 83); Number(_co, 571, 81);
        _cards.Clear();
        if (Current != null)
        {
            var chips = Current.Frame.Rows.Select(x => x.Ccd).Distinct().ToArray();
            if (chips.Length > 2) chips = [Row?.Ccd ?? chips[0]];
            float width = (_w - 40 - 12 * (chips.Length - 1)) / chips.Length;
            for (int i = 0; i < chips.Length; i++)
                _cards[chips[i]] = new(20 + (width + 12) * i, 108, width, 90);
        }
        Invalidate();
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Reflow(); }
    protected override void OnDpiChanged(DpiChangedEventArgs e) { base.OnDpiChanged(e); Reflow(); }

    private int IndexAt(PointF p)
    {
        if (!_table.Contains(p) || p.Y < _table.Y + Header || Current == null) return -1;
        int i = (int)((p.Y - _table.Y - Header) / _rowHeight);
        return i < Capacity && i + _skip < Current.Frame.Rows.Length ? i + _skip : -1;
    }
    private void Reveal()
    {
        if (Current == null || _rowHeight <= 0) return;
        int i = Array.FindIndex(Current.Frame.Rows, p => p.Core == _selected);
        _skip = Math.Clamp(_skip, Math.Max(0, i - Capacity + 1), Math.Max(0, i));
    }
    internal void SelectCore(int core)
    {
        if (Current == null || !Current.Frame.Rows.Any(p => p.Core == core)) return;
        _selected = core;
        Reveal();
        SyncInputs();
        Reflow();
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (Current != null && !(_f.Focused || _t.Focused || _co.Focused) && keyData is Keys.Up or Keys.Down)
        {
            var rows = Current.Frame.Rows;
            int i = Array.FindIndex(rows, x => x.Core == _selected);
            SelectCore(rows[Math.Clamp(i + (keyData == Keys.Down ? 1 : -1), 0, rows.Length - 1)].Core);
            return true;
        }
        if (keyData == Keys.F5 && !_offline) { ForceRead(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    private PointF Logical(Point p) => new(p.X / _scale, p.Y / _scale);
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (Current == null || e.Button != MouseButtons.Left) return;
        ActiveControl = null;
        var p = Logical(e.Location);
        int index = IndexAt(p);
        if (index >= 0) SelectCore(Current.Frame.Rows[index].Core);
        else if (_graph.Contains(p))
        {
            _previous = _down = e.Location;
            _dragged = false;
            Capture = true;
        }
        else foreach (var (ccd, card) in _cards)
        {
            if (!card.Contains(p)) continue;
            if (_selected != Row?.Core || Row?.Ccd != ccd) SelectCore(Current.Frame.Rows.First(r => r.Ccd == ccd).Core);
            if (p.X > card.Right - 48) Edit();
            break;
        }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var p = Logical(e.Location);
        if (_previous is Point prev && _down is Point start && e.Button == MouseButtons.Left)
        {
            if (Math.Abs(e.X - start.X) + Math.Abs(e.Y - start.Y) > 3) _dragged = true;
            if (_dragged && _plot.Mode == PlotMode.Surface)
            {
                _plot.Rotate((e.X - prev.X) / _scale, (e.Y - prev.Y) / _scale);
                _plot.Mouse = null;
                Invalidate();
            }
            _previous = e.Location;
            return;
        }
        int hover = IndexAt(p);
        bool onPlot = _graph.Contains(p);
        Cursor = hover >= 0 || _cards.Values.Any(r => r.Contains(p)) ? Cursors.Hand :
            onPlot ? _plot.Mode == PlotMode.Surface ? Cursors.SizeAll : Cursors.Cross : Cursors.Default;
        if (hover != _hover || onPlot || _plot.Mouse != null)
        {
            _hover = hover;
            _plot.Mouse = onPlot ? p : null;
            Invalidate();
        }
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1;
        _plot.Mouse = null;
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_down != null && !_dragged && _offline && _graph.Contains(Logical(e.Location)) && _plot.Probe is { } probe)
        {
            _f.Value = Math.Clamp((decimal)Math.Round(probe.MHz), _f.Minimum, _f.Maximum);
            _t.Value = Math.Clamp((decimal)Math.Round(probe.Temp, 1), _t.Minimum, _t.Maximum);
        }
        Capture = false;
        _previous = _down = null;
    }
    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (_graph.Contains(Logical(e.Location))) { _plot.Reset(); Invalidate(); }
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var p = Logical(e.Location);
        if (Current == null) return;
        if (_table.Contains(p))
            _skip = Math.Clamp(_skip - Math.Sign(e.Delta) * 3, 0, Math.Max(0, Current.Frame.Rows.Length - Capacity));
        else if (_graph.Contains(p) && _plot.Mode == PlotMode.Surface)
            _plot.Zoom = Math.Clamp(_plot.Zoom * (e.Delta > 0 ? 1.1f : 1 / 1.1f), .6f, 2.2f);
        Invalidate();
    }
}
