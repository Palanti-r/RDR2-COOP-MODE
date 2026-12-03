using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

// Default thumbnails are local assets. User-imported or fetched portraits override
// the defaults. Wiki requests are optional and user-initiated.
static class WikiPortraits
{
    const int MaxBytes = 5 * 1024 * 1024;
    public const int Width = 108, Height = 126;
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RDR2Coop", "Portraits");
    static readonly Dictionary<string, string> Pages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        {"PLAYER_ZERO","Arthur_Morgan"},{"PLAYER_THREE","John_Marston"},{"CS_MRSADLER","Sadie_Adler"},
        {"CS_DUTCH","Dutch_van_der_Linde"},{"CS_HOSEAMATTHEWS","Hosea_Matthews"},{"CS_CHARLESSMITH","Charles_Smith"},
        {"CS_JAVIERESCUELLA","Javier_Escuella"},{"CS_BILLWILLIAMSON","Bill_Williamson"},{"CS_MICAHBELL","Micah_Bell"},
        {"CS_ABIGAILROBERTS","Abigail_Marston"},{"CS_JACKMARSTON","Jack_Marston"},{"CS_UNCLE","Uncle"},
        {"CS_LENNY","Lenny_Summers"},{"CS_SEAN","Sean_MacGuire"},{"CS_KIERAN","Kieran_Duffy"},{"CS_KAREN","Karen_Jones"},
        {"CS_MARYBETH","Mary-Beth_Gaskill"},{"CS_TILLY","Tilly_Jackson"},{"CS_MOLLYOSHEA","Molly_O%27Shea"},
        {"CS_SUSANGRIMSHAW","Susan_Grimshaw"},{"CS_MRPEARSON","Simon_Pearson"},{"CS_LEOSTRAUSS","Leopold_Strauss"},
        {"CS_REVSWANSON","Orville_Swanson"},{"CS_JOSIAHTRELAWNY","Josiah_Trelawny"},{"CS_RAINSFALL","Rains_Fall"},
        {"CS_EAGLEFLIES","Eagle_Flies"},{"CS_BRONTE","Angelo_Bronte"},{"CS_COLMODRISCOLL","Colm_O%27Driscoll"},
        {"CS_LEVITICUSCORNWALL","Leviticus_Cornwall"},{"CS_MILTONANDREWS","Andrew_Milton"},{"CS_EDGARROSS","Edgar_Ross"},
        {"CS_CATHERINEBRAITHWAITE","Catherine_Braithwaite"}
    };

    public static string Page(string model) => model != null && Pages.TryGetValue(model, out string slug)
        ? "https://reddead.fandom.com/wiki/" + slug : null;

    static string PathFor(string model)
    {
        if (string.IsNullOrEmpty(model) || !Regex.IsMatch(model, @"\A[A-Za-z0-9_]{1,80}\z"))
            throw new ArgumentException("Choose a valid model first.");
        return Path.Combine(Folder, model.ToUpperInvariant() + ".png");
    }

    public static Bitmap Load(string model)
    {
        if (string.IsNullOrEmpty(model) || !Regex.IsMatch(model, @"\A[A-Za-z0-9_]{1,80}\z")) return null;
        string key = model.ToUpperInvariant();
        // User overrides first; then editable sidecar, then immutable embedded fallback.
        var cached = TryLoad(() => File.OpenRead(PathFor(key)));
        if (cached != null) return cached;
        var local = TryLoad(() => File.OpenRead(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
            "assets", "portraits", key + ".jpg")));
        if (local != null) return local;
        return TryLoad(() => typeof(WikiPortraits).Assembly.GetManifestResourceStream("CoopPortrait." + key + ".jpg"));
    }

    static Bitmap TryLoad(Func<Stream> open)
    {
        try
        {
            using (var file = open())
            {
                if (file == null || file.Length > MaxBytes) return null;
                using (var img = Image.FromStream(file, false, true))
                {
                    if (img.Width > 6000 || img.Height > 6000 || (long)img.Width * img.Height > 16000000) return null;
                    var result = new Bitmap(Width, Height, PixelFormat.Format24bppRgb);
                    using (var g = Graphics.FromImage(result))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        float scale = Math.Max(Width / (float)img.Width, Height / (float)img.Height);
                        float width = img.Width * scale, height = img.Height * scale;
                        g.DrawImage(img, (Width - width) / 2f, (Height - height) / 2f, width, height);
                    }
                    return result;
                }
            }
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is System.Runtime.InteropServices.ExternalException || ex is OutOfMemoryException) { return null; }
    }

    static byte[] Get(Uri uri, bool image)
    {
        if (uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
            (image ? uri.Host != "static.wikia.nocookie.net" : uri.Host != "reddead.fandom.com"))
            throw new InvalidDataException("Unexpected wiki resource address.");
        var request = (HttpWebRequest)WebRequest.Create(uri);
        request.UserAgent = "RDR2CoopCharacterPicker/1.0 (user-requested portrait)";
        request.Accept = image ? "image/png,image/jpeg,image/webp,image/*" : "text/html";
        request.Timeout = 10000;
        request.ReadWriteTimeout = 10000;
        request.AllowAutoRedirect = false;
        request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        using (var response = (HttpWebResponse)request.GetResponse())
        using (var input = response.GetResponseStream())
        using (var output = new MemoryStream())
        {
            if (response.StatusCode != HttpStatusCode.OK || response.ContentLength > MaxBytes ||
                (image && !response.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Wiki did not return a usable portrait.");
            byte[] buf = new byte[8192];
            int n;
            var deadline = DateTime.UtcNow.AddSeconds(15);
            while ((n = input.Read(buf, 0, buf.Length)) > 0)
            {
                if (DateTime.UtcNow > deadline || output.Length + n > MaxBytes) throw new InvalidDataException("Wiki resource exceeded the time or size limit.");
                output.Write(buf, 0, n);
            }
            return output.ToArray();
        }
    }

    public static void Fetch(string model)
    {
        string page = Page(model);
        if (page == null) throw new ArgumentException("No wiki page mapped for this model.");
        string html = Encoding.UTF8.GetString(Get(new Uri(page), false));
        // Open Graph image is the public article preview. Do not select actor
        // images by guessing filenames; users can override the page preview.
        string url = null;
        foreach (Match tag in Regex.Matches(html, @"<meta\b[^>]*>", RegexOptions.IgnoreCase))
        {
            if (string.Equals(Attribute(tag.Value, "property"), "og:image", StringComparison.OrdinalIgnoreCase))
            { url = Attribute(tag.Value, "content"); break; }
        }
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri) || uri.AbsolutePath.IndexOf("/images/", StringComparison.OrdinalIgnoreCase) < 0 ||
            uri.AbsolutePath.IndexOf("logo", StringComparison.OrdinalIgnoreCase) >= 0)
            throw new InvalidDataException("No article portrait found. Import a local picture instead.");
        using (var input = new MemoryStream(Get(uri, true))) Save(model, input);
    }

    static string Attribute(string tag, string key)
    {
        var m = Regex.Match(tag, @"\b" + key + @"\s*=\s*(?:""([^""]*)""|'([^']*)')", RegexOptions.IgnoreCase);
        return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value) : "";
    }

    public static void Import(string model, string path)
    {
        using (var input = File.OpenRead(path))
        {
            if (input.Length > MaxBytes) throw new InvalidDataException("Portrait file is larger than 5 MB.");
            Save(model, input);
        }
    }

    static void Save(string model, Stream input)
    {
        string path = PathFor(model);
        using (var source = Image.FromStream(input, false, true))
        {
            if (source.Width < 1 || source.Height < 1 || source.Width > 6000 || source.Height > 6000 ||
                (long)source.Width * source.Height > 16000000) throw new InvalidDataException("Portrait dimensions are too large.");
            using (var thumb = new Bitmap(Width, Height, PixelFormat.Format24bppRgb))
            using (var g = Graphics.FromImage(thumb))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                // Keep the original aspect ratio; crop centrally to a consistent card.
                float scale = Math.Max(Width / (float)source.Width, Height / (float)source.Height);
                float w = source.Width * scale, h = source.Height * scale;
                g.DrawImage(source, (Width - w) / 2f, (Height - h) / 2f, w, h);
                Directory.CreateDirectory(Folder);
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    thumb.Save(temp, ImageFormat.Png);
                    if (File.Exists(path)) File.Replace(temp, path, null);
                    else File.Move(temp, path);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
        }
    }
}
