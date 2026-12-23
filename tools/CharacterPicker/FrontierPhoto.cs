using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

// A shared right edge for the entire form, independent of the selected tab.
sealed class FrontierPhoto : Control
{
    internal const int MinimumPanelWidth = 230;
    const int MinimumQrSide = 128;

    internal int QrSide => Math.Max(MinimumQrSide,
        builtIn ? Width * 56 / 100 : Math.Min(Width / 2, Height / 5));

    readonly Bitmap photo;
    readonly Bitmap qr;
    readonly bool builtIn;

    public FrontierPhoto()
    {
        Name = "FrontierPhoto";
        TabStop = false;
        SetStyle(FrontierTheme.RoundedPaintStyles, true);
        photo = ReadOptional("LauncherPhoto.jpg", false);
        builtIn = photo == null;
        if (builtIn)
        {
            using (var stream = typeof(FrontierPhoto).Assembly.GetManifestResourceStream("LauncherWest"))
            using (var image = Image.FromStream(stream))
                photo = new Bitmap(image);
        }
        qr = ReadOptional("LauncherQR.png", true);
        AccessibleName = qr == null ? "Western photo with QR placeholder" : "Western photo with QR code";
    }

    static Bitmap ReadOptional(string file, bool square)
    {
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "RDR2Coop", file);
            if (!File.Exists(path) || new FileInfo(path).Length > 12 * 1024 * 1024) return null;
            using (var image = Image.FromFile(path))
            {
                if (image.Width > 4096 || image.Height > 4096 || (square && image.Width != image.Height)) return null;
                return new Bitmap(image);
            }
        }
        catch (Exception ex) when (ex is IOException || ex is ArgumentException ||
            ex is UnauthorizedAccessException || ex is OutOfMemoryException ||
            ex is System.Runtime.InteropServices.ExternalException) { return null; }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 2 || Height < 2) return;
        var g = e.Graphics;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        // Keep the entire subtitle visible. On tall windows extend only the
        // sky and dark clothing beyond the portrait, never the face or paper.
        int portraitHeight = (int)Math.Round((double)Width * photo.Height / photo.Width);
        int top = (int)Math.Round((Height - portraitHeight) * .4);
        if (builtIn)
        {
            if (top > 0)
            {
                g.DrawImage(photo, new Rectangle(0, 0, Width, top + 1), 0, 0, photo.Width, 2, GraphicsUnit.Pixel);
                int bottom = top + portraitHeight;
                g.DrawImage(photo, new Rectangle(0, bottom - 1, Width, Height - bottom + 1),
                    0, photo.Height - 2, photo.Width, 2, GraphicsUnit.Pixel);
            }
            g.DrawImage(photo, new Rectangle(0, top, Width, portraitHeight));
        }
        else
        {
            float scale = Math.Max((float)Width / photo.Width, (float)Height / photo.Height);
            float w = Width / scale, h = Height / scale;
            g.DrawImage(photo, ClientRectangle, (photo.Width - w) / 2f, (photo.Height - h) * .32f, w, h, GraphicsUnit.Pixel);
        }

        int fadeWidth = Math.Max(2, Width * (builtIn ? 14 : 28) / 100);
        var edge = new Rectangle(0, 0, fadeWidth, Height);
        Color ink = FrontierTheme.Ink;
        using (var fade = new LinearGradientBrush(edge, ink, Color.FromArgb(0, ink), 0f))
        {
            fade.Blend = new Blend { Positions = new[] { 0f, .25f, .5f, .75f, 1f },
                Factors = new[] { 0f, .16f, .5f, .84f, 1f } };
            g.FillRectangle(fade, edge);
        }

        int side = QrSide;
        // The paper in the bundled 725 x 2170 image is centered at (380, 1190).
        var box = builtIn
            ? new Rectangle(Width * 380 / 725 - side / 2, top + portraitHeight * 1190 / 2170 - side / 2, side, side)
            : new Rectangle((Width - side) / 2, Height - side - Height / 20, side, side);
        if (qr != null)
        {
            g.FillRectangle(Brushes.White, box);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            int pad = side / 12;
            g.DrawImage(qr, Rectangle.Inflate(box, -pad, -pad));
            return;
        }
        // Open corners mark the future code area without simulating a scannable code.
        using (var backing = new SolidBrush(Color.FromArgb(builtIn ? 24 : 160, ink))) g.FillRectangle(backing, box);
        using (var pen = new Pen(builtIn ? FrontierTheme.Leather : FrontierTheme.Gold, 2))
        {
            foreach (int dx in new[] { -1, 1 })
            foreach (int dy in new[] { -1, 1 })
            {
                int x = dx > 0 ? box.Left : box.Right, y = dy > 0 ? box.Top : box.Bottom;
                g.DrawLines(pen, new[] { new Point(x + dx * side / 5, y), new Point(x, y), new Point(x, y + dy * side / 5) });
            }
        }
        using (var font = new Font("Segoe UI", side * .19f, FontStyle.Bold, GraphicsUnit.Pixel))
            TextRenderer.DrawText(g, "QR", font, box, builtIn ? FrontierTheme.Leather : FrontierTheme.Cream,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { photo?.Dispose(); qr?.Dispose(); }
        base.Dispose(disposing);
    }
}
