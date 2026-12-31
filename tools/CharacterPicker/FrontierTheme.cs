using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

static class FrontierTheme
{
    // Match the approved gallery reference, without a gradient or grey tab rail.
    public static readonly Color Ink = Color.FromArgb(33, 24, 19), Leather = Color.FromArgb(73, 52, 41),
        Paper = Color.FromArgb(235, 219, 184), Cream = Color.FromArgb(255, 242, 211),
        Red = Color.FromArgb(139, 34, 30), Gold = Color.FromArgb(177, 134, 73);
    public static readonly Color Surface = Color.FromArgb(46, 33, 26), Muted = Color.FromArgb(218, 198, 169),
        Highlight = Color.FromArgb(90, 47, 35), Success = Color.FromArgb(158, 218, 158),
        Error = Color.FromArgb(255, 149, 128), AccentText = Color.FromArgb(222, 181, 120);
    public static readonly Font Heading = new Font("Segoe UI", 22f, FontStyle.Bold);
    public static readonly Font Navigation = new Font("Segoe UI", 12f, FontStyle.Regular);

    // Rounded corners depend on the entire current client rectangle. During
    // resize, repaint the old edge too, not just the newly exposed strip.
    public const ControlStyles RoundedPaintStyles = ControlStyles.UserPaint
        | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
        | ControlStyles.ResizeRedraw;

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float diameter = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
        if (diameter <= 0f) return path;
        path.AddArc(r.X, r.Y, diameter, diameter, 180, 90);
        path.AddArc(r.Right - diameter, r.Y, diameter, diameter, 270, 90);
        path.AddArc(r.Right - diameter, r.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(r.X, r.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRounded(Graphics g, RectangleF r, float radius, Color color)
    {
        if (r.Width <= 0f || r.Height <= 0f) return;
        using (var shape = Rounded(r, radius))
        using (var brush = new SolidBrush(color))
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.FillPath(brush, shape);
            g.SmoothingMode = old;
        }
    }

    public static void Apply(Control control, bool paper = false)
    {
        if (control is GroupBox) paper = true;
        Color back = paper ? Surface : Ink, fore = control is FrontierHelp || control.Name == "GroupHint" ? Muted : Cream;
        if (control is TabPage page) page.UseVisualStyleBackColor = false;
        control.BackColor = back;
        control.ForeColor = control.Name == "MenuSection" ? AccentText : fore;
        if (control is Button b && !(b is FrontierButton) && !(b is FrontierHintButton))
        {
            b.UseVisualStyleBackColor = false;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Leather; b.ForeColor = Cream;
            b.FlatAppearance.BorderColor = Gold;
            b.FlatAppearance.MouseOverBackColor = Red;
            b.Padding = new Padding(10, 5, 10, 5);
        }
        else if (control is TextBoxBase || control is ListBox || control is ComboBox)
        {
            control.BackColor = Ink; control.ForeColor = Cream;
            if (control is TextBoxBase edit)
            {
                bool viewer = edit.Multiline && edit.ReadOnly && edit.Parent is FrontierPaper;
                edit.BorderStyle = viewer ? BorderStyle.None : BorderStyle.FixedSingle;
                if (viewer) edit.BackColor = Surface;
            }
            if (control is ComboBox combo) combo.FlatStyle = FlatStyle.Flat;
            if (control is ListBox list) list.BorderStyle = BorderStyle.None;
        }
        else if (control is DataGridView table)
        {
            table.BackgroundColor = Ink;
            table.GridColor = Leather;
            table.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            table.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            table.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 9, 6, 9);
            table.ColumnHeadersDefaultCellStyle.SelectionBackColor = Leather;
            table.ColumnHeadersDefaultCellStyle.SelectionForeColor = Cream;
            table.DefaultCellStyle.Padding = new Padding(10, 4, 6, 4);
            table.BorderStyle = BorderStyle.None;
            table.EnableHeadersVisualStyles = false;
            table.ColumnHeadersDefaultCellStyle.BackColor = Leather;
            table.ColumnHeadersDefaultCellStyle.ForeColor = Cream;
            table.DefaultCellStyle.BackColor = Surface;
            table.DefaultCellStyle.ForeColor = Cream;
            table.DefaultCellStyle.SelectionBackColor = Highlight;
            table.DefaultCellStyle.SelectionForeColor = Cream;
            table.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(53, 38, 29);
            table.RowTemplate.Height = Math.Max(44, table.Font.Height + 18);
            table.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        }
        else if (control is LinkLabel link)
        {
            link.LinkColor = AccentText; link.ActiveLinkColor = Cream; link.VisitedLinkColor = Muted;
        }
        foreach (Control child in control.Controls) Apply(child, paper);
    }
}

// A regular button keeps native Tab, Space and Enter behavior. Keep the
// explanation available to assistive technology even without a pointer.
sealed class FrontierHintButton : Button
{
    readonly ToolTip _tip = new ToolTip { InitialDelay = 250, ReshowDelay = 100, AutoPopDelay = 9000 };

    public FrontierHintButton(string name)
    {
        Name = name;
        Text = "?";
        Cursor = Cursors.Hand;
        CausesValidation = false;
        Size = new Size(26, 26);
        Anchor = AnchorStyles.Right;
        Margin = new Padding(4);
        SetStyle(FrontierTheme.RoundedPaintStyles, true);
    }

    string _message = "";
    public void Explain(string title, string description)
    {
        AccessibleName = title + " help";
        AccessibleDescription = description;
        var lines = new List<string>();
        string line = "";
        foreach (var word in description.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Length > 0 && line.Length + word.Length >= 46)
            {
                lines.Add(line);
                line = "";
            }
            line += (line.Length == 0 ? "" : " ") + word;
        }
        lines.Add(line);
        _message = string.Join(Environment.NewLine, lines);
        _tip.SetToolTip(this, _message);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (Visible && !string.IsNullOrEmpty(AccessibleDescription))
            _tip.Show(_message, this, Width / 2, Height + 3, 9000);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
        _tip.Hide(this);
        return true;
    }

    protected override void OnLostFocus(EventArgs e)
    {
        if (!Disposing && !IsDisposed) _tip.Hide(this);
        base.OnLostFocus(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        bool active = Focused || ClientRectangle.Contains(PointToClient(MousePosition));
        var bounds = Rectangle.Inflate(ClientRectangle, -1, -1);
        FrontierTheme.FillRounded(e.Graphics, bounds, Height / 2f, active ? FrontierTheme.Red : FrontierTheme.Leather);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle,
            active ? FrontierTheme.Cream : FrontierTheme.AccentText,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}

sealed class FrontierCard : GroupBox
{
    public FrontierCard()
    {
        SetStyle(FrontierTheme.RoundedPaintStyles, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? FrontierTheme.Ink);
        FrontierTheme.FillRounded(e.Graphics, ClientRectangle, 12, FrontierTheme.Leather);
        FrontierTheme.FillRounded(e.Graphics, Rectangle.Inflate(ClientRectangle, -1, -1), 11, BackColor);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(15, 8, Math.Max(0, Width - 30 - Padding.Right - Font.Height), Font.Height + 4),
            FrontierTheme.Cream, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }
}

sealed class FrontierToggle : CheckBox
{
    public FrontierToggle()
    {
        SetStyle(FrontierTheme.RoundedPaintStyles | ControlStyles.Opaque, true);
        UseVisualStyleBackColor = false;
    }

    int Px(int units) => (int)Math.Round(units * DeviceDpi / 96.0);

    public override Size GetPreferredSize(Size proposedSize)
    {
        Size caption = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.SingleLine);
        return new Size(Px(52) + caption.Width, Math.Max(Px(30), caption.Height + Px(6)));
    }

    // The native checkbox only invalidates a small glyph. Our thumb travels
    // across a wider track, so explicitly invalidate both ends and the caption.
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        int h = Px(22), w = Px(40), inset = Px(3), size = h - 2 * inset;
        int y = (Height - h) / 2;
        FrontierTheme.FillRounded(g, new Rectangle(1, y, w, h), h / 2f,
            !Enabled ? FrontierTheme.Leather : Checked ? FrontierTheme.Red : Color.FromArgb(110, 82, 65));
        var color = Enabled ? FrontierTheme.Cream : FrontierTheme.Muted;
        var old = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var brush = new SolidBrush(color))
            g.FillEllipse(brush, 1 + (Checked ? w - size - inset : inset), y + inset, size, size);
        g.SmoothingMode = old;
        int left = Px(48);
        if (Width <= left) return;
        var caption = new Rectangle(left, 0, Width - left, Height);
        TextRenderer.DrawText(g, Text, Font, caption, color,
            TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, caption, color, BackColor);
    }
}

// Draw on a 24-unit canvas. The stable page key is independent of translated captions.
static class FrontierIcon
{
    public static void Draw(Graphics g, string key, Rectangle bounds, Color color)
    {
        var state = g.Save();
        try
        {
            g.TranslateTransform(bounds.Left, bounds.Top);
            g.ScaleTransform(bounds.Width / 24f, bounds.Height / 24f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var ink = new Pen(color, 1.65f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var solid = new SolidBrush(color))
            {
                void Stroke(params int[] xy)
                {
                    var points = new Point[xy.Length / 2];
                    for (int i = 0; i < points.Length; i++) points[i] = new Point(xy[2*i], xy[2*i+1]);
                    g.DrawLines(ink, points);
                }
                void Dot(int x, int y) => g.FillEllipse(solid, x - 1.3f, y - 1.3f, 2.6f, 2.6f);
                switch (key)
                {
                    case "Connection": // Horseshoe
                        g.DrawArc(ink, 2, 1, 20, 21, -32, 244);
                        g.DrawArc(ink, 7, 5, 10, 12, -38, 256);
                        Stroke(3,6, 3,3, 9,3, 8,7);
                        Stroke(21,6, 21,3, 15,3, 16,7);
                        Dot(5,11); Dot(19,11); Dot(7,16); Dot(17,16);
                        break;
                    case "VPS server": // Water tower
                        Stroke(3,7, 12,2, 21,7, 3,7);
                        Stroke(5,7, 6,14, 18,14, 19,7);
                        Stroke(5,10, 19,10);
                        Stroke(6,14, 4,22); Stroke(18,14, 20,22);
                        Stroke(6,14, 19,21); Stroke(18,14, 5,21);
                        break;
                    case "Room registries": // Trail sign
                        Stroke(11,3, 11,2, 14,2, 14,4);
                        Stroke(4,4, 18,4, 22,7, 18,10, 4,10, 4,4);
                        Stroke(20,12, 6,12, 2,15, 6,18, 20,18, 20,12);
                        Stroke(11,18, 11,22, 14,22, 14,18);
                        Dot(13,7); Dot(13,15);
                        break;
                    case "Visuals": // Field glasses
                        g.DrawEllipse(ink, 2,12,8,8); g.DrawEllipse(ink, 14,12,8,8);
                        Stroke(2,15, 6,5, 10,5, 10,16);
                        Stroke(22,15, 18,5, 14,5, 14,16);
                        Stroke(10,9, 14,9); Stroke(10,13, 14,13);
                        break;
                    case "Network": // Telegraph poles
                        Stroke(5,22, 5,2); Stroke(2,5, 9,5); Stroke(2,9, 9,9);
                        Stroke(19,21, 19,7); Stroke(16,9, 22,9);
                        g.DrawBezier(ink, 5,5, 9,12, 13,12, 19,9);
                        g.DrawBezier(ink, 5,9, 9,16, 13,16, 19,12);
                        break;
                    case "Key bindings": // Ward key
                        g.DrawEllipse(ink, 2,2,10,10); Dot(6,6);
                        Stroke(11,11, 21,21, 22,18, 19,15, 17,17);
                        Stroke(14,14, 16,12);
                        break;
                    case "Gameplay": // Sheriff's star
                        Stroke(12,2, 15,7, 22,7, 18,12, 22,17, 15,17, 12,22, 9,17, 2,17,
                            6,12, 2,7, 9,7, 12,2);
                        g.DrawEllipse(ink, 9,9,6,6);
                        break;
                    case "Games": // Pair of playing cards
                        Stroke(6,19, 2,6, 10,3, 11,6);
                        Stroke(9,6, 21,6, 21,21, 9,21, 9,6);
                        g.FillPolygon(solid, new[] { new Point(15,9), new Point(18,13), new Point(15,18), new Point(12,13) });
                        break;
                    case "Diagnostics": // Pocket watch
                        g.DrawEllipse(ink, 3,5,18,17);
                        Stroke(10,5, 9,2, 15,2, 14,5);
                        Stroke(12,9, 12,14, 16,16); Dot(12,14);
                        break;
                    default: // Saddlebag
                        Stroke(3,7, 21,7, 21,20, 3,20, 3,7);
                        Stroke(8,7, 9,4, 15,4, 16,7);
                        Stroke(3,10, 10,14, 14,14, 21,10);
                        g.DrawRectangle(ink, 10,12,4,5);
                        break;
                }
            }
        }
        finally { g.Restore(state); }
    }
}

// Real buttons, not an owner-drawn vertical Win32 tab strip. The inherited
// Button handles focus, Enter/Space, mnemonic and accessibility semantics.
sealed class FrontierButton : Button
{
    public bool Accent { get; set; }
    internal Color? FillOverride { get; set; }
    public string IconKey { get; set; }
    public bool NavigationItem { get; set; }
    public bool Active { get; set; }
    bool _hover, _pressed, _marqueeDisposed;
    readonly Timer _marquee = new Timer { Interval = 30 };
    readonly System.Diagnostics.Stopwatch _scrollClock = new System.Diagnostics.Stopwatch();

    void ResetMarquee()
    {
        if (_marqueeDisposed) return;
        _marquee?.Stop();
        _scrollClock?.Reset();
        Invalidate();
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); ResetMarquee(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); ResetMarquee(); }
    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); ResetMarquee(); }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); ResetMarquee(); }
    protected override void OnHandleDestroyed(EventArgs e) { ResetMarquee(); base.OnHandleDestroyed(e); }
    protected override void Dispose(bool disposing)
    {
        if (disposing && !_marqueeDisposed) { _marqueeDisposed = true; _marquee.Stop(); _marquee.Dispose(); }
        base.Dispose(disposing);
    }
    public FrontierButton()
    {
        SetStyle(FrontierTheme.RoundedPaintStyles | ControlStyles.Opaque, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        _marquee.Tick += (_, __) => Invalidate();
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = _pressed = false; ResetMarquee(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _pressed = e.Button == MouseButtons.Left; Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        Color fill = Active ? FrontierTheme.Red : !Enabled ? FrontierTheme.Leather : Accent ? FrontierTheme.Red
            : NavigationItem ? (_hover ? FrontierTheme.Leather : FrontierTheme.Ink) : FrontierTheme.Leather;
        if (Enabled && FillOverride.HasValue) fill = FillOverride.Value;
        if (_pressed && Enabled) fill = ControlPaint.Dark(fill);
        FrontierTheme.FillRounded(e.Graphics, ClientRectangle, 9, fill);
        var bounds = Rectangle.Inflate(ClientRectangle, -13, -3);
        string label = Text;
        if (NavigationItem && IconKey != null)
        {
            int side = Math.Min(Height - 4, (int)Math.Round(24 * DeviceDpi / 96.0));
            if (side > 0) FrontierIcon.Draw(e.Graphics, IconKey, new Rectangle(10, (Height - side) / 2, side, side),
                Active ? FrontierTheme.Cream : FrontierTheme.AccentText);
            bounds.X += side + 7;
            bounds.Width -= side + 7;
        }
        Color color = Enabled ? FrontierTheme.Cream : Color.FromArgb(180, 164, 145);
        const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsClipping;
        int textWidth = TextRenderer.MeasureText(e.Graphics, label, Font,
            new Size(int.MaxValue, int.MaxValue), flags).Width;
        if (bounds.Width > 0 && bounds.Height > 0 && textWidth > bounds.Width && _hover && Visible && !IsDisposed && !Disposing)
        {
            if (!_marquee.Enabled) { _scrollClock.Restart(); _marquee.Start(); }
            int overflow = textWidth - bounds.Width;
            const double pause = 0.9, speed = 35.0;
            double travel = overflow / speed;
            double phase = _scrollClock.Elapsed.TotalSeconds % (2 * (pause + travel));
            double offset = phase < pause ? 0 : phase < pause + travel ? (phase - pause) * speed
                : phase < 2 * pause + travel ? overflow : overflow - (phase - 2 * pause - travel) * speed;
            var state = e.Graphics.Save();
            try
            {
                e.Graphics.SetClip(bounds, CombineMode.Intersect);
                TextRenderer.DrawText(e.Graphics, label, Font,
                    new Rectangle(bounds.X - (int)offset, bounds.Y, textWidth, bounds.Height),
                    color, flags | TextFormatFlags.Left | TextFormatFlags.PreserveGraphicsClipping);
            }
            finally { e.Graphics.Restore(state); }
        }
        else
        {
            _marquee.Stop();
            _scrollClock.Reset();
            if (bounds.Width > 0 && bounds.Height > 0)
                TextRenderer.DrawText(e.Graphics, label, Font, bounds, color, flags |
                    (NavigationItem ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter) | TextFormatFlags.EndEllipsis);
        }
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -5, -5), FrontierTheme.Cream, fill);
    }
}

class FrontierPage : UserControl
{
    // Shown at the top of the tab's paper by FrontierPages so every tab explains
    // what it is for. Empty means no banner for that tab.
    public string HelpText { get; set; }
    public FrontierPage(string title)
    {
        Text = title; AutoScaleMode = AutoScaleMode.None;
        Dock = DockStyle.Fill; Margin = new Padding(0);
    }
}

sealed class FrontierPaper : Panel
{
    public FrontierPaper()
    {
        SetStyle(FrontierTheme.RoundedPaintStyles, true);
        Padding = new Padding(12); Dock = DockStyle.Fill; Margin = new Padding(0);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        FrontierTheme.FillRounded(e.Graphics, ClientRectangle, 12, FrontierTheme.Surface);
    }
}

// Word-wrapped "what this tab does" line the pages show above their content.
sealed class FrontierHelp : Label
{
    public FrontierHelp()
    {
        AutoSize = true; Dock = DockStyle.Fill;
        Font = FrontierTheme.Navigation; Margin = new Padding(0); Padding = new Padding(4, 4, 4, 12);
    }
}

sealed class FrontierPages : UserControl
{
    readonly FlowLayoutPanel _navigation = new FlowLayoutPanel
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
        AutoScroll = true, Padding = new Padding(0, 0, 8, 0), Margin = new Padding(0, 0, 12, 0)
    };
    readonly TableLayoutPanel _layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
    readonly Panel _pages = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
    readonly Label _title = new Label { Font = FrontierTheme.Heading, AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
    readonly FrontierHelp _help = new FrontierHelp();
    readonly FrontierHintButton _pageHint = new FrontierHintButton("PageHelp");
    readonly Dictionary<FrontierPage, FrontierButton> _buttons = new Dictionary<FrontierPage, FrontierButton>();
    FrontierPage _selected;
    public event EventHandler SelectedIndexChanged;
    public FrontierPage SelectedTab
    {
        get => _selected;
        set
        {
            if (value == _selected || value == null || !_buttons.ContainsKey(value)) return;
            _layout.SuspendLayout();
            try
            {
                if (_selected != null) { _selected.Hide(); _buttons[_selected].Active = false; _buttons[_selected].Invalidate(); }
                _selected = value;
                _buttons[value].Active = true; _buttons[value].Invalidate();
                value.Show(); value.BringToFront();
                _title.Text = _buttons[value].Text;
                _help.Text = value.HelpText ?? "";
                _pageHint.Explain(_title.Text, _help.Text);
                _pageHint.Visible = _help.Visible = _help.Text.Length > 0;
                _navigation.ScrollControlIntoView(_buttons[value]);
            }
            finally { _layout.ResumeLayout(true); }
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    public Panel LanguageSlot { get; } = new Panel { Dock = DockStyle.Top, Height = 52 };
    public FrontierPages()
    {
        AutoScaleMode = AutoScaleMode.None;
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 225));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var paper = new FrontierPaper();
        _layout.ColumnCount = 2;
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _layout.RowStyles.Insert(0, new RowStyle(SizeType.AutoSize));
        _layout.Controls.Add(_title, 0, 0);
        _layout.Controls.Add(_pageHint, 1, 0);
        _layout.Controls.Add(_help, 0, 1);
        _layout.SetColumnSpan(_help, 2);
        _layout.Controls.Add(_pages, 0, 2);
        _layout.SetColumnSpan(_pages, 2);
        paper.Controls.Add(_layout);
        var menu = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        _navigation.Controls.Add(new Label { Text = "★ RDR2 CO-OP", Height = 50, Width = 190,
            Font = new Font("Segoe UI", 15f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft });
        menu.Controls.Add(_navigation);
        LanguageSlot.Dock = DockStyle.Bottom;
        menu.Controls.Add(LanguageSlot);
        grid.Controls.Add(menu, 0, 0); grid.Controls.Add(paper, 1, 0);
        Controls.Add(grid);
    }
    bool settingsStarted;

    public void AddPage(FrontierPage page, string label = null)
    {
        if (_buttons.ContainsKey(page)) return;
        string section = page.Text == "Connection" ? "Multiplayer" : page.Text == "Diagnostics" ? "Tools" :
            page is SettingsPage && !settingsStarted ? "Settings" : null;
        if (page is SettingsPage) settingsStarted = true;
        if (section != null)
            _navigation.Controls.Add(new Label { Text = section.ToUpperInvariant(), Width = 180, Height = 32,
                Name = "MenuSection", Font = new Font("Segoe UI", 9f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft });
        var button = new FrontierButton
        {
            NavigationItem = true, IconKey = page.Text, Text = label ?? page.Text, Font = FrontierTheme.Navigation,
            AccessibleName = label ?? page.Text, Width = 184, Height = 44, Margin = new Padding(0, 2, 0, 6)
        };
        button.TextChanged += (_, __) => { if (_selected == page) { _title.Text = button.Text; _pageHint.Explain(_title.Text, _help.Text); } };
        button.Click += (_, __) => SelectedTab = page;
        _buttons.Add(page, button);
        _navigation.Controls.Add(button);
        page.Visible = false;
        _pages.Controls.Add(page);
        if (_selected == null) SelectedTab = page;
    }
}
