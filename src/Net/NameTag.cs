// Partners' names over their heads (0.8.0, Visuals.Names): what a tag says and how
// big it is, kept out of the game code so the tests can check it.
using System;
using System.Text.RegularExpressions;

namespace RDR2Coop.Net
{
    public static class NameTag
    {
        public const float HighlightRange = 150f;
        public const int FreshMs = 2000;
        public const float Range = 40f;   // further from you than this: no name
        const int MaxLength = 32;         // the protocol's name length (a hostile server could send 255)

        // Names come from other players: the game's ~x~ formatting codes come out (the
        // drawing drops any stray ~ < > as well).
        public static string Clean(string name)
        {
            string s = Regex.Replace(Regex.Replace(name ?? "", "~[^~]*~", ""), @"[<>~\p{Cc}]", "").Trim();
            return s.Length > MaxLength ? s.Substring(0, MaxLength) : s;
        }

        public static bool Fresh(long age, StateFlags flags) =>
            age >= 0 && age <= FreshMs && (flags & (StateFlags.InCutscene | StateFlags.ScreenFaded)) == 0;

        public static bool NeedsHelp(StateFlags flags) =>
            (flags & (StateFlags.Downed | StateFlags.Dead | StateFlags.InCutscene | StateFlags.ScreenFaded)) == StateFlags.Downed;

        public static bool InRange(float distance, bool throughWalls, int configuredRange) =>
            distance >= 0f && distance <= (throughWalls ? Math.Max(10, Math.Min(300, configuredRange)) : Range);

        // Text size: 0.40 up close, shrinking to 0.24 at Range.
        public static float Scale(float distance) => Math.Max(0.24f, Math.Min(0.40f, 0.42f - 0.0045f * distance));

        // The distance suffix on a name (Visuals.NameDistance), formatted like the party list: "Bob   42 m".
        public static string WithDistance(string name, float distance) =>
            name + "   " + PartyLines.Distance(distance);
    }
}
