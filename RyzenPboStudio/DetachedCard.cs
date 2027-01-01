using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace RyzenPboStudio;

/// <summary>Holds a card of the main window and can move it, with its controls and their values, into a window of its
/// own and back. A note with a button to put it back takes its place meanwhile.</summary>
internal sealed class DetachableCard : Panel
{
    private readonly Card _card;
    private readonly Control _body;
    private readonly Label _title;
    private readonly bool _row;
    private readonly Panel _detachSlot;
    private readonly Panel _header;   // hidden in the separate window, whose title bar shows the title
    private readonly Card _note;
    private readonly Func<float> _mainScale;   // layout scale of the main window (DPI x zoom)
    private CardWindow? _window;
    private string _statusText = "";
    private Color _statusColor = Theme.TextMid;

    /// <param name="row">The card is a single row without a title line; the title shows only in the separate window.</param>
    public DetachableCard(Card card, Control body, Label title, Func<float> mainScale, ToolTip tips, bool row = false)
    {
        _row = row;
        _card = card;
        _body = body;
        _title = title;
        _mainScale = mainScale;
        Dock = DockStyle.Fill;
        BackColor = Theme.Bg;

        var detach = new PillButton
        {
            Icon = PillIcon.Detach,
            Dock = DockStyle.Top,
            Height = 22,   // level with the title text
            Radius = 6,
            Normal = Theme.Surface,
            Hover = Theme.SurfaceHover,
            ForeColor = Theme.TextMid,
            BackColor = Theme.Surface,
        };
        detach.Click += (_, _) => BeginInvoke(Detach);
        tips.SetToolTip(detach, L.T("Open in a separate window"));

        _detachSlot = new Panel { Dock = DockStyle.Right, Width = 28, BackColor = Theme.Surface };
        _detachSlot.Controls.Add(detach);
        if (row)
        {
            _header = _detachSlot;
            _detachSlot.Padding = new Padding(0, 9, 0, 0);   // centers the button in the row
        }
        else
        {
            _header = new Panel { Dock = DockStyle.Top, Height = title.Height, BackColor = Theme.Surface };
            title.Dock = DockStyle.Fill;
            _header.Controls.Add(title);
            _header.Controls.Add(_detachSlot);
        }
        card.Controls.Add(body);
        card.Controls.Add(_header);

        _note = BuildNote();
        Controls.Add(card);
        Controls.Add(_note);
    }

    /// <summary>Shows the detach button; hidden for a card this CPU cannot use.</summary>
    public bool CanDetach { set => _detachSlot.Visible = value; }

    /// <summary>The window the card is in now.</summary>
    public Form? Host => _card.FindForm();

    /// <summary>Repeats the main window's status in the separate window.</summary>
    public void SetStatus(string text, Color color)
    {
        _statusText = text;
        _statusColor = color;
        _window?.SetStatus(text, color);
    }

    /// <summary>Ends the separate window with the program, without moving the card back.</summary>
    public void CloseWindow() => _window?.Dispose();

    private Card BuildNote()
    {
        var text = new Label
        {
            Text = L.T("Shown in a separate window"),
            AutoSize = true,
            Anchor = AnchorStyles.None,
            ForeColor = Theme.TextMid,
            BackColor = Theme.Surface,
            Font = new Font(Theme.FontFamily, 9.5F),
            Margin = _row ? new Padding(0, 0, 16, 0) : new Padding(0, 0, 0, 12),
        };
        var back = new PillButton
        {
            Text = L.T("Put back into the main window"),
            Height = _row ? 30 : 32,
            Radius = 7,
            Anchor = AnchorStyles.None,
            Normal = Theme.SurfaceAlt,
            Hover = Theme.SurfaceHover,
            ForeColor = Theme.TextHi,
            BackColor = Theme.Surface,
            Font = new Font(Theme.FontFamily, 9.5F),
            Margin = new Padding(0),
        };
        back.Width = Math.Max(96, DpiForm.DesignPx(TextRenderer.MeasureText(back.Text, back.Font).Width) + 28);
        back.Click += (_, _) => BeginInvoke(PutBack);

        // The empty rows or columns on both sides keep the note in the middle.
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
        if (_row)
        {
            layout.ColumnCount = 4;
            layout.RowCount = 1;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(text, 1, 0);
            layout.Controls.Add(back, 2, 0);
        }
        else
        {
            layout.ColumnCount = 1;
            layout.RowCount = 4;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            layout.Controls.Add(text, 0, 1);
            layout.Controls.Add(back, 0, 2);
        }

        var note = new Card { Dock = DockStyle.Fill, Padding = _card.Padding, Visible = false };
        note.Controls.Add(layout);
        return note;
    }

    private void Detach()
    {
        if (_window != null || FindForm() is not { } main) return;
        float scale = _mainScale();
        int offset = Theme.Px(24, scale);
        var at = _card.PointToScreen(new Point(offset, offset));
        var content = _body.GetPreferredSize(Size.Empty);
        var size = new Size(_row ? _card.Padding.Horizontal + content.Width : _card.Width, _card.Padding.Vertical + content.Height);

        var window = _window = new CardWindow(_title, main.Icon, at, scale);
        window.PutBackRequested += PutBack;
        window.SetStatus(_statusText, _statusColor);
        _header.Visible = false;
        MoveCard(window.Content, 1f);
        window.FitTo(size);
        _note.Visible = true;
        window.Show();
    }

    private void PutBack()
    {
        if (_window is not { } window || FindForm() is not { } main) return;
        _window = null;
        window.Hide();
        window.MoveToScreenOf(main);   // both at the same DPI before the card changes windows
        MoveCard(this, _mainScale() / window.LayoutScale);
        _note.Visible = false;
        _header.Visible = true;
        window.Dispose();
    }

    /// <summary>Moves the card and rescales it. Font sizes are taken before the move, as WinForms may replace fonts when
    /// a control passes through a parent at another DPI.</summary>
    private void MoveCard(Control to, float rel)
    {
        var fonts = new List<(Control Control, Font Font, float Size)>();
        void Collect(Control c)
        {
            fonts.Add((c, c.Font, c.Font.Size * rel));
            foreach (Control child in c.Controls) Collect(child);
        }
        Collect(_card);

        to.SuspendLayout();
        to.Controls.Add(_card);
        _card.BringToFront();   // docked last, so it fills what is left
        foreach (var (c, font, size) in fonts)
            if (!ReferenceEquals(c.Font, font) || Math.Abs(font.Size - size) > 0.001f)
                c.Font = new Font(c.Font.FontFamily, size, c.Font.Style);
        if (Math.Abs(rel - 1f) > 0.0005f) _card.Scale(new SizeF(rel, rel));
        to.ResumeLayout(true);
    }
}

/// <summary>Window for one detached card: title bar, card, status line. It has no owner, so it stays visible while the main
/// window is minimized. Closing it asks for the card to be put back.</summary>
internal sealed class CardWindow : Form
{
    private const int TitleH = 38, StatusH = 28, Side = 10;   // 96-DPI pixels

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    private readonly CardTitleBar _titleBar;
    private readonly CardStatusLine _status = new() { Dock = DockStyle.Bottom };
    private readonly Label _title;

    /// <summary>Panel the card is placed in.</summary>
    public Panel Content { get; } = new() { Dock = DockStyle.Fill, BackColor = Theme.Bg };

    /// <summary>Scale the window is laid out for (DPI x zoom of the main window when the card was detached).</summary>
    public float LayoutScale { get; private set; }

    public event Action? PutBackRequested;

    public CardWindow(Label title, Icon? icon, Point location, float scale)
    {
        LayoutScale = scale;
        _title = title;
        Text = title.Text;
        if (icon != null) Icon = icon;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        BackColor = Theme.Bg;
        ForeColor = Theme.TextHi;
        StartPosition = FormStartPosition.Manual;
        Location = location;

        _titleBar = new CardTitleBar { Dock = DockStyle.Top, Text = title.Text };
        Controls.Add(Content);
        Controls.Add(_status);
        Controls.Add(_titleBar);
        _titleBar.Height = Theme.Px(TitleH, scale);
        _status.Height = Theme.Px(StatusH, scale);
        Content.Padding = new Padding(Theme.Px(Side, scale), 0, Theme.Px(Side, scale), 0);

        // Handles first: a font set before is scaled again when the handle is created on a screen at another DPI.
        _ = Handle;
        _ = _titleBar.Handle;
        _ = _status.Handle;
        Content.BringToFront();   // docked last; creating the handles changed the order
        float pt = scale * 96f / MainForm.SystemDpi;
        _titleBar.Font = new Font(Theme.FontFamily, 10F * pt, FontStyle.Bold);
        _status.Font = new Font(Theme.FontFamily, 8.75F * pt);

        title.TextChanged += OnTitleChanged;   // the Curve Shaper title tells its mode
    }

    public void SetStatus(string text, Color color) => _status.Set(text, color);

    /// <summary>Sizes the window for a card of this size and keeps it inside the work area.</summary>
    public void FitTo(Size card)
    {
        ClientSize = new Size(card.Width + Content.Padding.Horizontal, card.Height + _titleBar.Height + _status.Height);
        PlaceInside(Screen.FromControl(this).WorkingArea, Location);
    }

    public void MoveToScreenOf(Form main)
    {
        var b = main.WindowState == FormWindowState.Normal ? main.Bounds : main.RestoreBounds;
        if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
        PlaceInside(Screen.FromRectangle(b).WorkingArea, b.Location);
    }

    private void PlaceInside(Rectangle wa, Point p) => Location = new Point(
        Math.Clamp(p.X, wa.Left, Math.Max(wa.Left, wa.Right - Width)),
        Math.Clamp(p.Y, wa.Top, Math.Max(wa.Top, wa.Bottom - Height)));

    private void OnTitleChanged(object? sender, EventArgs e) => Text = _titleBar.Text = _title.Text;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style |= 0x00020000 | 0x00080000;   // WS_MINIMIZEBOX | WS_SYSMENU
            cp.ClassStyle |= 0x00020000;           // CS_DROPSHADOW
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            int round = 2;   // DWMWCP_ROUND, Windows 11 only
            DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));   // DWMWA_WINDOW_CORNER_PREFERENCE
            int border = ColorTranslator.ToWin32(Theme.Border);
            DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int));  // DWMWA_BORDER_COLOR
        }
        catch { /* Square corners are acceptable. */ }
    }

    protected override void WndProc(ref Message m)
    {
        if (!DpiForm.HandleBlockedClick(this, m, _titleBar)) base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            BeginInvoke(() => PutBackRequested?.Invoke());
        }
        base.OnFormClosing(e);
    }

    /// <summary>WinForms has scaled the control fonts for the new DPI; scale the layout to match.</summary>
    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        e.Cancel = true;   // WinForms would resize only the window
        base.OnDpiChanged(e);
        float f = (float)e.DeviceDpiNew / e.DeviceDpiOld;
        LayoutScale *= f;
        Scale(new SizeF(f, f));
        Location = e.SuggestedRectangle.Location;
    }

    protected override bool OnGetDpiScaledSize(int deviceDpiOld, int deviceDpiNew, ref Size desiredSize)
    {
        desiredSize = DpiForm.ScaledSize(Size, deviceDpiOld, deviceDpiNew);
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _title.TextChanged -= OnTitleChanged;
        base.Dispose(disposing);
    }

    /// <summary>Title with minimize, put back and close buttons; dragging it moves the window.</summary>
    private sealed class CardTitleBar : Control
    {
        private const int BtnMin = 0, BtnBack = 1, BtnClose = 2, BtnCount = 3;
        private const int WM_NCLBUTTONDOWN = 0xA1, HTCAPTION = 2;

        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private readonly ToolTip _tip = new() { InitialDelay = 350, ReshowDelay = 120 };
        private int _hover = -1, _pressed = -1;

        public CardTitleBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        private float S => Height / (float)TitleH;

        private Rectangle BtnRect(int i)
        {
            float s = S;
            int w = Theme.Px(34, s), h = Theme.Px(26, s), gap = Theme.Px(3, s);
            return new Rectangle(Width - Theme.Px(8, s) - (BtnCount - i) * w - (BtnCount - 1 - i) * gap, (Height - h) / 2, w, h);
        }

        private int Hit(Point p)
        {
            for (int i = 0; i < BtnCount; i++)
                if (BtnRect(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            float s = S;
            int left = Theme.Px(16, s);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(left, 0, Math.Max(1, BtnRect(0).Left - left), Height), Theme.TextHi,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < BtnCount; i++) DrawButton(g, i, s);
        }

        private void DrawButton(Graphics g, int i, float s)
        {
            var r = BtnRect(i);
            bool hot = _hover == i;
            if (hot)
            {
                using var bg = new SolidBrush(i == BtnClose ? Theme.Danger : Theme.SurfaceAlt);
                using var path = Theme.RoundRect(r, Theme.Px(6, s));
                g.FillPath(bg, path);
            }
            float cx = r.Left + r.Width / 2f, cy = r.Top + r.Height / 2f, h = 4.5f * s;
            using var pen = new Pen(hot ? (i == BtnClose ? Color.White : Theme.TextHi) : Theme.TextMid, 1.4f * s)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round,
            };
            switch (i)
            {
                case BtnMin:
                    g.DrawLine(pen, cx - h, cy, cx + h, cy);
                    break;
                case BtnBack:   // two overlapping squares, as on a system restore button
                    float d = 2.5f * s;
                    g.DrawRectangle(pen, cx - h, cy - h + d, 2 * h - d, 2 * h - d);
                    g.DrawLines(pen, new[] { new PointF(cx - h + d, cy - h), new PointF(cx + h, cy - h), new PointF(cx + h, cy + h - d) });
                    break;
                default:
                    g.DrawLine(pen, cx - h, cy - h, cx + h, cy + h);
                    g.DrawLine(pen, cx - h, cy + h, cx + h, cy - h);
                    break;
            }
        }

        private void SetHover(int i)
        {
            if (_hover == i) return;
            _hover = i;
            Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
            _tip.SetToolTip(this, i > BtnMin ? L.T("Put back into the main window") : null);
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); SetHover(Hit(e.Location)); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); SetHover(-1); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            _pressed = Hit(e.Location);
            if (_pressed >= 0 || FindForm() is not { } form) return;
            ReleaseCapture();
            SendMessage(form.Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int pressed = _pressed;
            _pressed = -1;
            if (e.Button != MouseButtons.Left || pressed < 0 || Hit(e.Location) != pressed || FindForm() is not { } form) return;
            SetHover(-1);
            if (pressed == BtnMin) form.WindowState = FormWindowState.Minimized;
            else form.Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _tip.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>One line with a colored dot and the status text.</summary>
    private sealed class CardStatusLine : Control
    {
        private string _text = "";
        private Color _color = Theme.TextMid;

        public CardStatusLine()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        public void Set(string text, Color color)
        {
            _text = text;
            _color = color;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            float s = Height / (float)StatusH, d = 6 * s;
            int left = Theme.Px(16, s), textX = left + Theme.Px(13, s);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var dot = new SolidBrush(_color);
            g.FillEllipse(dot, left, (Height - d) / 2f, d, d);
            TextRenderer.DrawText(g, _text, Font, new Rectangle(textX, 0, Math.Max(1, Width - textX - left), Height), Theme.TextMid,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }
}
