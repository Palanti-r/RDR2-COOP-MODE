using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

// The desktop launcher cannot use RDR2's in-engine font aliases. Reuse the
// repository's OFL Oswald locally, with no system font installation.
static class LauncherFonts
{
    static readonly PrivateFontCollection Fonts = new PrivateFontCollection();
    static IntPtr _memory;
    [DllImport("gdi32.dll")]
    static extern IntPtr AddFontMemResourceEx(IntPtr font, uint size, IntPtr reserved, ref uint count);
    public static Font Body()
    {
        try
        {
            if (Fonts.Families.Length == 0)
            {
                using (var stream = typeof(LauncherFonts).Assembly.GetManifestResourceStream("CoopOswald"))
                using (var bytes = new MemoryStream())
                {
                    if (stream == null) return SystemFonts.MessageBoxFont;
                    stream.CopyTo(bytes);
                    byte[] data = bytes.ToArray();
                    _memory = Marshal.AllocHGlobal(data.Length);
                    Marshal.Copy(data, 0, _memory, data.Length);
                    Fonts.AddMemoryFont(_memory, data.Length);
                    uint count = 0;
                    AddFontMemResourceEx(_memory, (uint)data.Length, IntPtr.Zero, ref count);
                }
            }
            return new Font(Fonts.Families[0], SystemFonts.MessageBoxFont.Size, FontStyle.Regular);
        }
        catch (Exception) { return SystemFonts.MessageBoxFont; }
    }
}
