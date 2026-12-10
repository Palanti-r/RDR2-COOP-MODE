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
        if (control is Button b && !(b is FrontierButton) && !(b is FrontierPortrait))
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
        using (var heading = new Font("Segoe UI", 30f, FontStyle.Bold))
            TextRenderer.DrawText(e.Graphics, "RDR2 CO-OP", heading,
                new Rectangle(24, 7, Math.Max(0, Width - 48), Math.Max(0, Height * 3 / 5)),
                FrontierTheme.Cream, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(e.Graphics, _version.ToUpperInvariant(), Font,
            new Rectangle(25, Height * 3 / 5, Math.Max(0, Width - 50), Math.Max(0, Height * 2 / 5 - 8)),
            FrontierTheme.Paper, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}

// Real buttons, not an owner-drawn vertical Win32 tab strip. The inherited
// Button handles focus, Enter/Space, mnemonic and accessibility semantics.
sealed class FrontierButton : Button
{
    public bool Accent { get; set; }
    public bool NavigationItem { get; set; }
    public bool Active { get; set; }
    bool _hover, _pressed;
    public FrontierButton()
    {
        SetStyle(FrontierTheme.RoundedPaintStyles, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = _pressed = false; Invalidate(); }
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
        TextRenderer.DrawText(e.Graphics, NavigationItem ? Text.ToUpperInvariant() : Text, Font, bounds,
            Enabled ? FrontierTheme.Cream : Color.FromArgb(180, 164, 145),
            (NavigationItem ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter) |
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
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
        grid.Controls.Add(_navigation, 0, 0); grid.Controls.Add(paper, 1, 0);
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

sealed class FrontierPortrait : Button
{
    public bool Active { get; set; }
    public FrontierPortrait()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        SetStyle(FrontierTheme.RoundedPaintStyles, true);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(FrontierTheme.Paper);
        Color fill = Active ? FrontierTheme.Red : FrontierTheme.Leather;
        FrontierTheme.FillRounded(e.Graphics, ClientRectangle, 10, fill);
        int inset = 8, imageHeight = Math.Max(1, Height - 65);
        var photo = new Rectangle(inset, inset, Math.Max(1, Width - inset * 2), imageHeight);
        if (Image != null)
        {
            var state = e.Graphics.Save();
            using (var clip = FrontierTheme.Rounded(photo, 8))
            {
                e.Graphics.SetClip(clip);
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                float scale = Math.Max(photo.Width / (float)Image.Width, photo.Height / (float)Image.Height);
                float w = Image.Width * scale, h = Image.Height * scale;
                e.Graphics.DrawImage(Image, photo.X + (photo.Width - w) / 2f, photo.Y + (photo.Height - h) / 2f, w, h);
            }
            e.Graphics.Restore(state);
        }
        TextRenderer.DrawText(e.Graphics, Text, Font,
            new Rectangle(inset, imageHeight + inset + 3, Math.Max(1, Width - inset * 2), Math.Max(1, Height - imageHeight - inset - 7)),
            Enabled ? FrontierTheme.Cream : Color.FromArgb(200, 187, 165),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -4, -4), FrontierTheme.Cream, fill);
    }
}
