using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

// A shared right edge for the entire form, independent of the selected tab.
sealed class FrontierPhoto : Control
{
    readonly Bitmap photo;
    readonly Bitmap qr;

    public FrontierPhoto()
    {
        Name = "FrontierPhoto";
        Dock = DockStyle.Right;
        TabStop = false;
        SetStyle(FrontierTheme.RoundedPaintStyles, true);
        photo = ReadOptional("LauncherPhoto.jpg", false);
        if (photo == null)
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
        float scale = Math.Max((float)Width / photo.Width, (float)Height / photo.Height);
        float w = Width / scale, h = Height / scale;
        g.DrawImage(photo, ClientRectangle, (photo.Width - w) / 2f, (photo.Height - h) * .32f, w, h, GraphicsUnit.Pixel);

        int fadeWidth = Math.Max(2, Width * 28 / 100);
        var edge = new Rectangle(0, 0, fadeWidth, Height);
        Color ink = FrontierTheme.Ink;
        using (var fade = new LinearGradientBrush(edge, ink, Color.FromArgb(0, ink), 0f))
        {
            fade.Blend = new Blend { Positions = new[] { 0f, .25f, .5f, .75f, 1f },
                Factors = new[] { 0f, .16f, .5f, .84f, 1f } };
            g.FillRectangle(fade, edge);
        }

        int side = Math.Min(Width / 2, Height / 5);
        if (side < 64) return;
        var box = new Rectangle((Width - side) / 2, Height - side - Height / 20, side, side);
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
        using (var backing = new SolidBrush(Color.FromArgb(160, ink))) g.FillRectangle(backing, box);
        using (var pen = new Pen(FrontierTheme.Gold, 2))
        {
            foreach (int dx in new[] { -1, 1 })
            foreach (int dy in new[] { -1, 1 })
            {
                int x = dx > 0 ? box.Left : box.Right, y = dy > 0 ? box.Top : box.Bottom;
                g.DrawLines(pen, new[] { new Point(x + dx * side / 5, y), new Point(x, y), new Point(x, y + dy * side / 5) });
            }
        }
        using (var font = new Font("Segoe UI", side * .19f, FontStyle.Bold, GraphicsUnit.Pixel))
            TextRenderer.DrawText(g, "QR", font, box, FrontierTheme.Cream,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { photo?.Dispose(); qr?.Dispose(); }
        base.Dispose(disposing);
    }
}
