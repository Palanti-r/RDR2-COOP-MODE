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
        if (control is Button b && !(b is FrontierButton))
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
            if (control is TextBoxBase edit) edit.BorderStyle = BorderStyle.FixedSingle;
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
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(15, 8, Math.Max(0, Width - 30), Font.Height + 4),
            FrontierTheme.Cream, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }
}

sealed class FrontierToggle : CheckBox
{
    public FrontierToggle()
    {
        SetStyle(FrontierTheme.RoundedPaintStyles, true);
        Padding = new Padding(28, 3, 0, 3);
        MinimumSize = new Size(0, 30);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int y = (Height - 22) / 2;
        FrontierTheme.FillRounded(e.Graphics, new Rectangle(0, y, 40, 22), 11,
            !Enabled ? FrontierTheme.Leather : Checked ? FrontierTheme.Red : Color.FromArgb(110, 82, 65));
        var color = Enabled ? FrontierTheme.Cream : FrontierTheme.Muted;
        FrontierTheme.FillRounded(e.Graphics, new Rectangle(Checked ? 21 : 3, y + 3, 16, 16), 8, color);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(48, 0, Math.Max(0, Width - 48), Height),
            color, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle, color, BackColor);
    }
}

// Real buttons, not an owner-drawn vertical Win32 tab strip. The inherited
// Button handles focus, Enter/Space, mnemonic and accessibility semantics.
sealed class FrontierButton : Button
{
    public bool Accent { get; set; }
    public bool Underline { get; set; }
    public string Glyph { get; set; }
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
        if (Underline)
        {
            fill = _hover ? FrontierTheme.Surface : BackColor;
            e.Graphics.Clear(fill);
            if (Active)
                using (var brush = new SolidBrush(FrontierTheme.AccentText))
                    e.Graphics.FillRectangle(brush, 0, Height - 3, Width, 3);
        }
        else FrontierTheme.FillRounded(e.Graphics, ClientRectangle, 9, fill);
        var bounds = Rectangle.Inflate(ClientRectangle, -13, -3);
        string label = Text;
        if (NavigationItem && Glyph != null)
        {
            using (var icons = new Font("Segoe MDL2 Assets", 13f))
                TextRenderer.DrawText(e.Graphics, Glyph, icons, new Rectangle(8, 0, 30, Height),
                    Active ? FrontierTheme.Cream : FrontierTheme.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine);
            bounds.X += 31;
            bounds.Width -= 31;
        }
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
        _layout.RowStyles.Insert(0, new RowStyle(SizeType.AutoSize));
        _layout.Controls.Add(_title, 0, 0);
        _layout.Controls.Add(_help, 0, 1);
        _layout.Controls.Add(_pages, 0, 2);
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

    static string IconFor(string name)
    {
        switch (name)
        {
            case "Connection": return "\uE701";
            case "VPS server": return "\uE968";
            case "Room registries": return "\uE8FD";
            case "Visuals": return "\uE7B3";
            case "Network": return "\uE774";
            case "Key bindings": return "\uE765";
            case "Gameplay": return "\uE734";
            case "Games": return "\uE7FC";
            case "Diagnostics": return "\uE9D9";
            default: return "\uE713";
        }
    }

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
            NavigationItem = true, Glyph = IconFor(page.Text), Text = label ?? page.Text, Font = FrontierTheme.Navigation,
            AccessibleName = label ?? page.Text, Width = 184, Height = 44, Margin = new Padding(0, 2, 0, 6)
        };
        button.TextChanged += (_, __) => { if (_selected == page) _title.Text = button.Text; };
        button.Click += (_, __) => SelectedTab = page;
        _buttons.Add(page, button);
        _navigation.Controls.Add(button);
        page.Visible = false;
        _pages.Controls.Add(page);
        if (_selected == null) SelectedTab = page;
    }
}
