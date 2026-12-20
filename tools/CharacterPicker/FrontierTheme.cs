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
        if (control is FrontierPage || control is TabPage || control is FrontierHelp) paper = true;
        if (control is Form || control is FrontierPages || control is FrontierPaper || control is FrontierBanner) paper = false;
        Color back = paper ? Paper : Ink, fore = paper ? Ink : Cream;
        if (control is TabPage page) page.UseVisualStyleBackColor = false;
        control.BackColor = back;
        control.ForeColor = fore;
        if (control is Button b && !(b is FrontierButton))
        {
            b.UseVisualStyleBackColor = false;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Leather; b.ForeColor = Cream;
            b.FlatAppearance.BorderColor = Gold;
            b.FlatAppearance.MouseOverBackColor = Red;
            b.Padding = new Padding(10, 5, 10, 5);
        }
        else if (control is TextBoxBase || control is ComboBox)
        {
            control.BackColor = Cream; control.ForeColor = Ink;
        }
        else if (control is DataGridView table)
        {
            table.BackgroundColor = Paper;
            table.GridColor = Color.FromArgb(208, 190, 154);
            table.BorderStyle = BorderStyle.None;
            table.EnableHeadersVisualStyles = false;
            table.ColumnHeadersDefaultCellStyle.BackColor = Leather;
            table.ColumnHeadersDefaultCellStyle.ForeColor = Cream;
            table.DefaultCellStyle.BackColor = Cream;
            table.DefaultCellStyle.ForeColor = Ink;
            table.DefaultCellStyle.SelectionBackColor = Red;
            table.DefaultCellStyle.SelectionForeColor = Cream;
            table.AlternatingRowsDefaultCellStyle.BackColor = Paper;
            table.RowTemplate.Height = Math.Max(30, table.Font.Height + 10);
            table.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        }
        else if (control is LinkLabel link)
        {
            link.LinkColor = Red; link.ActiveLinkColor = Ink; link.VisitedLinkColor = Leather;
        }
        foreach (Control child in control.Controls) Apply(child, paper);
    }
}

sealed class FrontierBanner : Panel
{
    readonly string _version;
    public FrontierBanner(string title)
    {
        SetStyle(FrontierTheme.RoundedPaintStyles, true);
        _version = title; Dock = DockStyle.Fill;
        Margin = new Padding(0, 0, 0, 12);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        // OnPaintBackground clears the invalidated area to Ink before this
        // full-size shape is drawn, including the previous corner locations.
        FrontierTheme.FillRounded(e.Graphics, ClientRectangle, 11, FrontierTheme.Red);
        if (Width >= 620 && Height > 40) DrawFrontier(e.Graphics);
        using (var body = LauncherFonts.Body())
        using (var heading = new Font(body.FontFamily, 30f, FontStyle.Bold))
            TextRenderer.DrawText(e.Graphics, "RDR2 CO-OP", heading,
                new Rectangle(24, 7, Math.Max(0, Width - 48), Math.Max(0, Height * 3 / 5)),
                FrontierTheme.Cream, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(e.Graphics, _version.ToUpperInvariant(), Font,
            new Rectangle(25, Height * 3 / 5, Math.Max(0, Width - 50), Math.Max(0, Height * 2 / 5 - 8)),
            FrontierTheme.Paper, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }

    // Scale a two-layer mesa silhouette to the right of the title.
    void DrawFrontier(Graphics g)
    {
        var state = g.Save();
        g.TranslateTransform(Width - 8, Height - 1);
        g.ScaleTransform(Math.Min(1.6f, (Width - 390) / 400f), Height / 100f);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var sun = new SolidBrush(FrontierTheme.Paper))
        using (var far = new SolidBrush(Color.FromArgb(97, 30, 25)))
        using (var near = new SolidBrush(FrontierTheme.Ink))
        {
            g.FillEllipse(sun, -155, -86, 66, 66);
            g.FillPolygon(far, new[] { new Point(-400,0), new Point(-329,-19), new Point(-290,-20),
                new Point(-260,-38), new Point(-226,-37), new Point(-210,-57), new Point(-185,-56),
                new Point(-172,-30), new Point(-132,-49), new Point(-90,-30), new Point(-42,-33),
                new Point(0,-53), new Point(0,0) });
            g.FillPolygon(near, new[] { new Point(-325,0), new Point(-252,-9), new Point(-204,-8),
                new Point(-165,-21), new Point(-125,-16), new Point(-86,-35), new Point(-81,-60),
                new Point(-65,-62), new Point(-61,-76), new Point(-32,-76), new Point(-27,-49),
                new Point(-15,-45), new Point(0,-26), new Point(0,0) });
            using (var pen = new Pen(FrontierTheme.Ink, 2))
                for (int i = 0; i < 3; i++)
                {
                    int x = -288 + i * 22, y = i == 1 ? -70 : -61;
                    g.DrawLines(pen, new[] { new Point(x,y), new Point(x+7,y+3), new Point(x+14,y-1) });
                }
        }
        g.Restore(state);
    }
}

// Real buttons, not an owner-drawn vertical Win32 tab strip. The inherited
// Button handles focus, Enter/Space, mnemonic and accessibility semantics.
sealed class FrontierButton : Button
{
    public bool Accent { get; set; }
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
        SetStyle(FrontierTheme.RoundedPaintStyles, true);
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
        Color fill = !Enabled ? FrontierTheme.Leather : Accent || Active ? FrontierTheme.Red
            : NavigationItem ? (_hover ? FrontierTheme.Leather : FrontierTheme.Ink) : FrontierTheme.Leather;
        if (_pressed && Enabled) fill = ControlPaint.Dark(fill);
        FrontierTheme.FillRounded(e.Graphics, ClientRectangle, 9, fill);
        var bounds = Rectangle.Inflate(ClientRectangle, -13, -3);
        string label = NavigationItem ? Text.ToUpperInvariant() : Text;
        Color color = Enabled ? FrontierTheme.Cream : Color.FromArgb(180, 164, 145);
        const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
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
        FrontierTheme.FillRounded(e.Graphics, ClientRectangle, 12, FrontierTheme.Paper);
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
    readonly TableLayoutPanel _layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
    readonly Panel _pages = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
    readonly FrontierHelp _help = new FrontierHelp();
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
                _help.Text = value.HelpText ?? "";
                _help.Visible = _help.Text.Length > 0;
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
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _layout.Controls.Add(_help, 0, 0);
        _layout.Controls.Add(_pages, 0, 1);
        paper.Controls.Add(_layout);
        var menu = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        menu.Controls.Add(_navigation);
        menu.Controls.Add(LanguageSlot);
        grid.Controls.Add(menu, 0, 0); grid.Controls.Add(paper, 1, 0);
        Controls.Add(grid);
    }
    public void AddPage(FrontierPage page, string label = null)
    {
        if (_buttons.ContainsKey(page)) return;
        var button = new FrontierButton
        {
            NavigationItem = true, Text = label ?? page.Text, Font = FrontierTheme.Navigation,
            AccessibleName = label ?? page.Text, Width = 184, Height = 44, Margin = new Padding(0, 2, 0, 6)
        };
        button.Click += (_, __) => SelectedTab = page;
        _buttons.Add(page, button);
        _navigation.Controls.Add(button);
        page.Visible = false;
        _pages.Controls.Add(page);
        if (_selected == null) SelectedTab = page;
    }
}
