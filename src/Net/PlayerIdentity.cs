// Shared player presentation, independent of game APIs and System.Drawing.
using System;
using System.Text.RegularExpressions;

namespace RDR2Coop.Net
{
    public static class PlayerIdentity
    {
        // The relay assigns the lowest free ID in a four-player room.
        // Colors follow the ID, not the role, so host migration doesn't recolor players.
        static readonly (byte r, byte g, byte b)[] Palette =
        {
            (255, 215, 120), // gold
            (112, 205, 255), // blue
            (145, 235, 155), // green
            (237, 165, 250)  // violet
        };

        public static (byte r, byte g, byte b) ColorOf(byte id) =>
            id == 0 ? ((byte)220, (byte)220, (byte)220) : Palette[(id - 1) % Palette.Length];

        public static string Label(string name, bool host, bool you = false, int maxName = 32)
        {
            // Reserve the host marker for the actual server-assigned role.
            string clean = Regex.Replace(NameTag.Clean(name), @"\[HOST\]", "", RegexOptions.IgnoreCase).Trim();
            int limit = Math.Max(1, Math.Min(32, maxName));
            if (clean.Length > limit) clean = clean.Substring(0, limit);
            if (clean.Length == 0) clean = "?";
            return (host ? "[HOST] " : "") + clean + (you ? " (you)" : "");
        }
    }
}
