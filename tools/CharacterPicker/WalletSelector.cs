using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// The QR resource is keyed by the exact address used for display and copy.
// Only the network can be changed. No file, INI or network lookup is used.
sealed class WalletSelector : TableLayoutPanel
{
    const string Evm = "0x09d2ea30da9d1430e570fd16341a726bf5609cba";
    static readonly (string code, string network, string address)[] Networks =
    {
        ("TRC20", "TRON (TRC20)", "TKBvgSCEGkzz2gKz5qzsD9uVWWkjJxZh3b"),
        ("ARB", "Arbitrum One", Evm),
        ("TON", "TON", "UQDYZK_DrJV12PpKsAZUjaeZ0EscVaTvC-vf4MUIEv7bRoHc"),
        ("ETH", "Ethereum", Evm)
    };

    readonly NetworkButton[] choices = new NetworkButton[Networks.Length];
    readonly FrontierButton copy = new FrontierButton { Name = "CopyWallet", Text = "Copy address", Accent = true };
    readonly Timer feedback = new Timer { Interval = 2000 };
    readonly Label address = new Label { Name = "WalletAddress", TextAlign = ContentAlignment.MiddleCenter, UseMnemonic = false };
    readonly Label title = new Label { Name = "WalletNetwork", TextAlign = ContentAlignment.MiddleCenter };
    readonly Timer fade = new Timer { Interval = 16 };
    readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
    Button hovered;
    Color copyStart;
    int selected;
    public Bitmap Code { get; private set; }

    public WalletSelector()
    {
        Name = "WalletSelector";
        SetStyle(FrontierTheme.RoundedPaintStyles, true);
        title.Font = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel);
        address.Font = new Font("Consolas", 13, GraphicsUnit.Pixel);
        copy.Font = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel);
        // One fixed token, four selectable networks and a full-width address.
        SuspendLayout();
        ColumnCount = choices.Length;
        RowCount = 5;
        GrowStyle = TableLayoutPanelGrowStyle.FixedSize;
        Padding = new Padding(6, 2, 6, 4);
        for (int i = 0; i < ColumnCount; i++)
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / ColumnCount));
        foreach (int height in new[] { 28, 57, 19, 38 })
            RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var token = new Label { Name = "WalletToken", Text = "USDT", Font = title.Font,
            TextAlign = ContentAlignment.MiddleCenter };
        AddCell(token, 0, 0, 1);
        AddCell(title, 1, 0, ColumnCount - 1);
        for (int i = 0; i < choices.Length; i++)
        {
            int index = i;
            var option = new NetworkButton { Name = "Wallet" + Networks[i].code, Text = Networks[i].code,
                AccessibleName = Networks[i].network, TabIndex = i, Cursor = Cursors.Hand };
            option.Click += (_, __) => Choose(index);
            choices[i] = option;
            AddCell(option, i, 1, 1);
        }
        AddCell(new Label { Text = "Wallet address", Name = "WalletAddressHeading",
            Font = new Font("Segoe UI", 12, FontStyle.Bold, GraphicsUnit.Pixel),
            TextAlign = ContentAlignment.MiddleCenter }, 0, 2, ColumnCount);
        AddCell(address, 0, 3, ColumnCount);
        AddCell(copy, 0, 4, ColumnCount);
        ResumeLayout(true);
        copy.TabIndex = choices.Length;
        copy.Click += (_, __) =>
        {
            try { Clipboard.SetText(Networks[selected].address); copy.Text = "Copied"; }
            catch (System.Runtime.InteropServices.ExternalException ex) { copy.Text = "Copy failed"; ActionError.Show(this, "Copy address", "Clipboard unavailable.", ex); }
            feedback.Stop();
            feedback.Start();
        };
        feedback.Tick += (_, __) => { feedback.Stop(); copy.Text = "Copy address"; };
        fade.Tick += (_, __) => PaintFade(Math.Min(1, clock.Elapsed.TotalMilliseconds / 130.0));
        foreach (var choice in choices) WatchHover(choice);
        WatchHover(copy);
        copy.Cursor = Cursors.Hand;
        Choose(0);
    }

    void WatchHover(Button button)
    {
        button.MouseEnter += (_, __) => { hovered = button; StartFade(); };
        button.MouseLeave += (_, __) =>
        {
            if (hovered != button) return;
            hovered = null;
            StartFade();
        };
    }

    // Only the fill fades. The gold border, QR and copy target switch together.
    void StartFade()
    {
        if (IsDisposed || Disposing) return;
        foreach (var choice in choices) choice.Start = choice.Fill;
        copyStart = copy.FillOverride ?? FrontierTheme.Red;
        if (!IsHandleCreated || !Visible || !SystemInformation.IsMenuAnimationEnabled || SystemInformation.HighContrast)
        {
            PaintFade(1);
            return;
        }
        clock.Restart();
        fade.Start();
    }

    void PaintFade(double progress)
    {
        double t = progress * (2 - progress);
        Color Blend(Color a, Color b) => Color.FromArgb(
            (int)Math.Round(a.R + (b.R - a.R) * t),
            (int)Math.Round(a.G + (b.G - a.G) * t),
            (int)Math.Round(a.B + (b.B - a.B) * t));
        foreach (var choice in choices)
        {
            var target = choice.Active ? FrontierTheme.Leather : FrontierTheme.Surface;
            if (hovered == choice) target = choice.Active ? Color.FromArgb(91, 67, 48) : Color.FromArgb(62, 45, 34);
            var fill = Blend(choice.Start, target);
            if (choice.Fill == fill) continue;
            choice.Fill = fill;
            choice.Invalidate();
        }
        var red = Blend(copyStart, hovered == copy ? Color.FromArgb(163, 47, 39) : FrontierTheme.Red);
        if (copy.FillOverride != red) { copy.FillOverride = red; copy.Invalidate(); }
        if (progress >= 1) { fade.Stop(); clock.Reset(); }
    }

    void Choose(int index)
    {
        var entry = Networks[index];
        using (var stream = typeof(WalletSelector).Assembly.GetManifestResourceStream("Wallet." + entry.address + ".png"))
        using (var image = Image.FromStream(stream))
        {
            var next = new Bitmap(image);
            Code?.Dispose();
            Code = next;
        }
        selected = index;
        feedback.Stop();
        copy.Text = "Copy address";
        title.Text = entry.network;
        int split = entry.address.Length / 2;
        address.Text = entry.address.Insert(split, Environment.NewLine);
        address.AccessibleName = entry.address;
        for (int i = 0; i < choices.Length; i++)
        {
            choices[i].Active = i == index;
            choices[i].AccessibleDescription = i == index ? "Selected" : "";
            choices[i].Invalidate();
        }
        StartFade();
        Parent?.Invalidate();
    }

    void AddCell(Control control, int column, int row, int span)
    {
        control.Dock = DockStyle.Fill;
        control.Margin = new Padding(1);
        Controls.Add(control, column, row);
        SetColumnSpan(control, span);
    }

    protected override void OnCellPaint(TableLayoutCellPaintEventArgs e)
    {
        base.OnCellPaint(e);
        if (e.Row == 0 || e.Row == 2)
        {
            using (var pen = new Pen(FrontierTheme.Gold))
                e.Graphics.DrawLine(pen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { fade.Dispose(); feedback.Dispose(); Code?.Dispose(); }
        base.Dispose(disposing);
    }

    sealed class NetworkButton : Button
    {
        public bool Active;
        public Color Start, Fill = FrontierTheme.Surface;
        public NetworkButton()
        {
            SetStyle(FrontierTheme.RoundedPaintStyles, true);
            Font = new Font("Segoe UI", 11, FontStyle.Bold, GraphicsUnit.Pixel);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            FrontierTheme.FillRounded(g, ClientRectangle, 10, Active ? FrontierTheme.Gold : Fill);
            FrontierTheme.FillRounded(g, Rectangle.Inflate(ClientRectangle, -2, -2), 8, Fill);
            var state = g.Save();
            g.TranslateTransform(Width / 2f - 13, 5);
            using (var pen = new Pen(Color.White, 1.5f) { LineJoin = LineJoin.Round })
            {
                switch (Text)
                {
                    case "TRC20":
                        g.FillEllipse(Brushes.Firebrick, 0, 0, 26, 26);
                        g.DrawPolygon(pen, new[] { new Point(5,5), new Point(17,7), new Point(21,11), new Point(12,22) });
                        g.DrawLines(pen, new[] { new Point(5,5), new Point(14,13), new Point(17,7) });
                        g.DrawLines(pen, new[] { new Point(21,11), new Point(14,13), new Point(12,22) });
                        break;
                    case "ARB":
                        g.FillPolygon(Brushes.SteelBlue, new[] { new Point(2,7), new Point(13,1), new Point(24,7), new Point(24,19), new Point(13,25), new Point(2,19) });
                        pen.Width = 2.5f;
                        g.DrawLine(pen, 5,19,11,7);
                        g.DrawLine(pen, 10,20,16,7);
                        pen.Color = Color.LightSkyBlue;
                        g.DrawLine(pen, 17,12,21,20);
                        g.DrawLine(pen, 14,17,17,22);
                        break;
                    case "TON":
                        g.FillEllipse(Brushes.DodgerBlue, 0, 0, 26, 26);
                        g.DrawPolygon(pen, new[] { new Point(5,7), new Point(21,7), new Point(13,21) });
                        g.DrawLine(pen, 13,7,13,21);
                        break;
                    case "ETH":
                        g.FillEllipse(Brushes.RoyalBlue, 0, 0, 26, 26);
                        g.FillPolygon(Brushes.White, new[] { new Point(13,2), new Point(20,13), new Point(13,16), new Point(6,13) });
                        g.FillPolygon(Brushes.LightSteelBlue, new[] { new Point(13,2), new Point(20,13), new Point(13,16) });
                        g.FillPolygon(Brushes.White, new[] { new Point(6,15), new Point(13,18), new Point(20,15), new Point(13,24) });
                        break;
                }
            }
            g.Restore(state);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 31, Width, 20), FrontierTheme.Cream,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (Focused) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -3, -3), Color.White, FrontierTheme.Ink);
        }
    }
}
