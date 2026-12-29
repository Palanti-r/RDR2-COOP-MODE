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
    readonly WalletSelector wallet = new WalletSelector();
    readonly bool builtIn;

    public FrontierPhoto()
    {
        Name = "FrontierPhoto";
        TabStop = false;
        SetStyle(FrontierTheme.RoundedPaintStyles, true);
        photo = ReadOptional("LauncherPhoto.jpg");
        builtIn = photo == null;
        if (builtIn)
        {
            using (var stream = typeof(FrontierPhoto).Assembly.GetManifestResourceStream("LauncherWest"))
            using (var image = Image.FromStream(stream))
                photo = new Bitmap(image);
        }
        AccessibleName = "USDT network and wallet QR code";
        Controls.Add(wallet);
    }

    static Bitmap ReadOptional(string file)
    {
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "RDR2Coop", file);
            if (!File.Exists(path) || new FileInfo(path).Length > 12 * 1024 * 1024) return null;
            using (var image = Image.FromFile(path))
            {
                if (image.Width > 4096 || image.Height > 4096) return null;
                return new Bitmap(image);
            }
        }
        catch (Exception ex) when (ex is IOException || ex is ArgumentException ||
            ex is UnauthorizedAccessException || ex is OutOfMemoryException ||
            ex is System.Runtime.InteropServices.ExternalException) { return null; }
    }

    Rectangle QrBox()
    {
        int side = QrSide;
        int portrait = (int)Math.Round((double)Width * photo.Height / photo.Width);
        int center = (int)Math.Round((Height - portrait) * .4) + portrait * 1190 / 2170;
        int x = builtIn ? Width * 380 / 725 : Width / 2;
        int y = builtIn ? center - side / 2 : Height - 220 - side;
        return new Rectangle(x - side / 2, Math.Max(0, Math.Min(y, Height - side - 210)), side, side);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (photo == null || wallet == null) return;
        int width = Math.Min(280, Math.Max(0, Width - 16));
        int y = Math.Min(Height - 198, QrBox().Bottom + Math.Max(14, Width / 12));
        wallet.SetBounds((Width - width) / 2, y, width, 188);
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

        var box = QrBox();
        var qr = wallet.Code;
        // The embedded matrix includes a four-module quiet zone. Keep all
        // modules the same whole-pixel size even when resizing the window.
        int pixels = (box.Width / qr.Width) * qr.Width;
        g.FillRectangle(Brushes.White, box);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        int inset = (box.Width - pixels) / 2;
        g.DrawImage(qr, new Rectangle(box.Left + inset, box.Top + inset, pixels, pixels),
            0, 0, qr.Width, qr.Height, GraphicsUnit.Pixel);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) photo?.Dispose();
        base.Dispose(disposing);
    }
}
