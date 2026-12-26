using System.Drawing.Drawing2D;

namespace RyzenPboStudio;

/// <summary>Asks before MCP control is switched on. Cards and badges match the Voltage Alignment dialog.</summary>
internal static class McpControlDialog
{
    public static bool Ask(IWin32Window owner)
    {
        const int CardWidth = 620, PadX = 16, PadY = 12, InnerW = CardWidth - 2 * PadX, BadgeW = 26;
        Color bodyText = Color.FromArgb(0xCF, 0xD7, 0xE3);
        Color riskFill = Color.FromArgb(0x1B, 0x17, 0x1D), riskStroke = Color.FromArgb(0x4E, 0x22, 0x25);
        Color riskTitle = Color.FromArgb(0xF8, 0x71, 0x71), riskText = Color.FromArgb(0xD7, 0xDC, 0xE6);
        using var bodyFont = new Font(Theme.FontFamily, 9.5F);
        using var titleFont = new Font(Theme.FontFamily, 9.5F, FontStyle.Bold);

        (string Name, string Text)[] items =
        {
            (L.T("Tests"), L.T("Start and stop tests")),
            ("CO / CS", L.T("Write CO and CS")),
            (L.T("Voltage Alignment"), L.T("Lower CO step by step automatically")),
            ("PBO Limits", L.T("Change PBO Limits: FMax / PPT / TDC / EDC / Scalar")),
            (L.T("CCD limit"), L.T("Limit the maximum CCD frequency")),
            (L.T("Profiles"), L.T("Save and load profiles")),
            (L.T("Memory"), L.T("Fill in memory targets")),
        };

        using var dlg = new DpiForm
        {
            Text = L.T("MCP control"),
            TitleIcon = TitleGlyph.Warning,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = Theme.Bg,
            ForeColor = Theme.TextHi,
            Font = bodyFont,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };
        dlg.HandleCreated += (_, _) => DarkTitleBar.Apply(dlg.Handle);

        static TableLayoutPanel Grid(Color back, params int[] columns)
        {
            var grid = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = columns.Length,
                BackColor = back,
                Margin = Padding.Empty,
            };
            foreach (int width in columns) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width));
            return grid;
        }
        static Label Line(string text, int width, Color color, Color back, Font font, int top, int bottom) => new()
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(width, 0),
            ForeColor = color,
            BackColor = back,
            Font = font,
            Margin = new Padding(0, top, 0, bottom),
        };

        var root = Grid(Theme.Bg, CardWidth);
        root.Padding = new Padding(20, 16, 20, 18);
        // Add root first so child controls inherit the dialog font before they are measured.
        dlg.Controls.Add(root);

        Card AddCard(Color fill, Color stroke, TableLayoutPanel inner, int left)
        {
            var card = new Card { Fill = fill, Stroke = stroke, Radius = 10, BackColor = Theme.Bg, Margin = new Padding(0, 0, 0, 10) };
            inner.Location = new Point(left, PadY);
            card.Controls.Add(inner);
            root.Controls.Add(card);
            DpiForm.FitHeight(card, CardWidth, inner, PadY * 2);
            return card;
        }

        // What AI can do
        int nameW = items.Max(i => DpiForm.DesignPx(TextRenderer.MeasureText(i.Name, titleFont).Width)) + 12;
        int textW = InnerW - BadgeW - nameW;
        var list = Grid(Theme.Surface, BadgeW, nameW, textW);
        for (int i = 0; i < items.Length; i++)
        {
            int bottom = i == items.Length - 1 ? 0 : 6;
            var badge = new Panel { Size = new Size(18, 18), BackColor = Theme.Surface, Margin = new Padding(0, 1, 8, bottom) };
            badge.Paint += (_, e) => PaintCheck(e.Graphics, badge.Size);
            list.Controls.Add(badge, 0, i);
            list.Controls.Add(Line(items[i].Name, nameW, Theme.TextHi, Theme.Surface, titleFont, 1, bottom), 1, i);
            list.Controls.Add(Line(items[i].Text, textW, bodyText, Theme.Surface, bodyFont, 1, bottom), 2, i);
        }
        var actions = Grid(Theme.Surface, InnerW);
        actions.Controls.Add(Line(L.T("When on, AI can manage this program through MCP and do the following without confirmation"),
            InnerW, Theme.TextHi, Theme.Surface, titleFont, 0, 9));
        actions.Controls.Add(list);
        AddCard(Theme.Surface, Theme.Border, actions, PadX);

        // Risk
        var risk = Grid(riskFill, InnerW - 4);
        risk.Controls.Add(Line(L.T("Risk warning"), InnerW - 4, riskTitle, riskFill, titleFont, 0, 5));
        risk.Controls.Add(Line(L.T("Unstable values can crash or restart the PC. Save your work first. Only the user can write to the BIOS."),
            InnerW - 4, riskText, riskFill, bodyFont, 0, 0));
        var riskCard = AddCard(riskFill, riskStroke, risk, PadX + 4);
        var strip = new Panel { Location = new Point(1, 10), Size = new Size(3, riskCard.Height - 20), BackColor = Theme.Accent };
        riskCard.SizeChanged += (_, _) => strip.Height = riskCard.Height - 2 * strip.Top;
        riskCard.Controls.Add(strip);
        strip.BringToFront();

        var ok = new PillButton
        {
            Text = L.T("Turn on"),
            DialogResult = DialogResult.OK,
            Size = new Size(104, 34),
            Radius = 8,
            BackColor = Theme.Bg,
            Normal = Theme.Accent,
            Hover = Theme.AccentHover,
            ForeColor = Theme.AccentText,
            Font = titleFont,
            Margin = Padding.Empty,
        };
        var cancel = new PillButton
        {
            Text = L.T("Cancel"),
            DialogResult = DialogResult.Cancel,
            Size = new Size(104, 34),
            Radius = 8,
            BackColor = Theme.Bg,
            Normal = Theme.SurfaceAlt,
            Hover = Theme.SurfaceHover,
            Outline = Theme.Border,
            ForeColor = Theme.TextHi,
            Font = bodyFont,
            Margin = new Padding(10, 0, 0, 0),
        };
        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 4, 0, 0),
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        root.Controls.Add(buttons);
        dlg.AcceptButton = ok;
        dlg.CancelButton = cancel;
        return dlg.ShowDialog(owner) == DialogResult.OK;
    }

    private static void PaintCheck(Graphics g, Size size)
    {
        float s = size.Height / 18f;
        g.Clear(Theme.Surface);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Theme.RoundRect(new Rectangle(0, 0, size.Width - 1, size.Height - 1), size.Height * 5 / 18);
        using var fill = new SolidBrush(Color.FromArgb(0x12, 0x29, 0x1B));
        using var stroke = new Pen(Color.FromArgb(0x24, 0x69, 0x3F));
        using var check = new Pen(Color.FromArgb(0x5A, 0xD6, 0x8A), 1.8f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.FillPath(fill, path);
        g.DrawPath(stroke, path);
        g.DrawLines(check, new[] { new PointF(5f * s, 8.8f * s), new PointF(7.7f * s, 11.5f * s), new PointF(12.3f * s, 6f * s) });
    }
}
