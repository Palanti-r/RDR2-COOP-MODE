using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

sealed class Setting
{
    static readonly HashSet<string> ConnectionKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Name", "RunServer", "Server", "Port", "Password", "PreferHost", "HostPort", "HostPassword",
        "RoomName", "Public", "UPnP", "GuestCharacter", "AppearAs", "ListServer",
    };

    public readonly string Section, Key, Default, Description;
    public string Label => Regex.Replace(Key, @"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ");

    Setting(string section, string key, string fallback, string description)
    {
        Section = section;
        Key = key;
        Default = fallback;
        Description = description;
    }

    public static IEnumerable<Setting> FromTemplate(string text)
    {
        using (var reader = new StringReader(text))
        {
            string section = "", line;
            var comments = new List<string>();
            while ((line = reader.ReadLine()) != null)
            {
                line = line.Trim();
                if (line.StartsWith("[") && line.EndsWith("]")) section = line.Substring(1, line.Length - 2);
                if (line.StartsWith("; "))
                {
                    comments.Add(line.Substring(2));
                    continue;
                }
                int equals = line.IndexOf('=');
                if (section.Length > 0 && equals > 0 && !line.StartsWith(";"))
                {
                    string key = line.Substring(0, equals).Trim();
                    if (section != "Coop" || !ConnectionKeys.Contains(key))
                    {
                        string description = string.Join(" ", comments);
                        if (description.StartsWith(key + ":", StringComparison.OrdinalIgnoreCase))
                            description = description.Substring(key.Length + 1).TrimStart();
                        yield return new Setting(section, key, line.Substring(equals + 1).Trim(), description);
                    }
                }
                comments.Clear();
            }
        }
    }

    // Settings read by the mod that aren't listed in the default INI.
    public static IEnumerable<Setting> Additional()
    {
        foreach (string key in new[] { "Poker", "Blackjack", "Dominoes", "Dice", "Race", "Duel", "Shooting", "Hunting" })
            yield return new Setting("Games", key, "Yes", "Enable this co-op game or contest.");
    }

    public string[] Choices()
    {
        if (Default == "Yes" || Default == "No") return new[] { "Yes", "No" };
        if (Default == "True" || Default == "False") return new[] { "True", "False" };
        if (Key == "VehicleMode") return new[] { "glide", "drive" };
        return Array.Empty<string>();
    }
}
