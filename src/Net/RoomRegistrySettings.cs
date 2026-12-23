using System;
using System.Collections.Generic;
using System.Linq;

namespace RDR2Coop.Net
{
    // Shared by the game and Windows picker; preserve a deliberate empty list.
    public static class RoomRegistrySettings
    {
        public const string DefaultUrl = "https://192.144.12.248";
        public const string ReserveUrl = "https://rdr2coop-rooms.beese.workers.dev";
        public const int MaxRegistries = 8;

        public static bool TryNormalize(string value, out string url)
        {
            url = null;
            string text = (value ?? "").Trim();
            if (text.Length == 0 || text.Length > 2048 || text.Any(char.IsControl) || text.Contains(";")) return false;
            if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
                || string.IsNullOrWhiteSpace(uri.Host) || uri.UserInfo.Length != 0
                || uri.Query.Length != 0 || uri.Fragment.Length != 0) return false;
            url = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
            const string rooms = "/v1/rooms";
            if (url.EndsWith(rooms, StringComparison.Ordinal)) url = url.Substring(0, url.Length - rooms.Length);
            return true;
        }

        public static string[] Read(string setting, out string warning)
        {
            warning = null;
            string text = (setting ?? "").Trim();
            if (text.Length == 0) return new[] { DefaultUrl };
            if (text.Equals("off", StringComparison.OrdinalIgnoreCase)) return Array.Empty<string>();
            var list = new List<string>();
            foreach (string part in text.Split(';'))
            {
                if (!TryNormalize(part, out string url)) { warning = "Invalid room registry URL ignored."; continue; }
                if (list.Contains(url)) continue;
                if (list.Count >= MaxRegistries) { warning = "Room registry limit exceeded; extra entries ignored."; break; }
                list.Add(url);
            }
            return list.ToArray();
        }

        public static string Write(IEnumerable<string> urls)
        {
            var list = urls.ToArray();
            return list.Length == 0 ? "off" : string.Join(";", list);
        }
    }
}
