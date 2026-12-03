using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml;
using System.Xml.Linq;
using RDR2Coop.Net;

static class PlayableNpcProfiles
{
    const string DataFile = "metapeds.ymt";
    const string ModFolder = "RDR2CoopPlayableCharacters";
    const string GamePath = "update:/x64/packs/base/data/" + DataFile;

    const string BuiltInTable = "CoopPlayableCharacters.ymt";
    public static bool HasBuiltInTable => typeof(PlayableNpcProfiles).Assembly.GetManifestResourceInfo(BuiltInTable) != null;

    static XDocument ReadBuiltInTable()
    {
        using (var stream = typeof(PlayableNpcProfiles).Assembly.GetManifestResourceStream(BuiltInTable))
        {
            if (stream == null) throw new InvalidDataException("This picker has no built-in character table.");
            return ReadXml(stream, DataFile);
        }
    }

    public static string[] BuiltInModels() => PlayableProfiles(ReadBuiltInTable()).Select(ModelName).ToArray();

    public static (string path, string[] models) InstallBuiltIn(string gameDirectory, string model, bool forcePlayerAnimations = false) =>
        Install(gameDirectory, ReadBuiltInTable(), model, forcePlayerAnimations);

    internal static (string path, string[] models) Install(string gameDirectory, XDocument table, string model, bool forcePlayerAnimations = false)
    {
        if (model != null && !CharacterPolicy.NeedsDefaultOutfit(model))
            throw new ArgumentException("Choose a supported NPC guest character.");
        if (forcePlayerAnimations && model == null)
            throw new ArgumentException("Choose one guest to override its weapon animation group.");
        if (!File.Exists(Path.Combine(gameDirectory, "RDR2.exe")))
            throw new DirectoryNotFoundException("Choose the folder containing RDR2.exe.");
        if (!File.Exists(Path.Combine(gameDirectory, "vfs.asi")))
            throw new FileNotFoundException("Install Lenny's Mod Loader in the game folder first.");

        using (var mutex = new Mutex(false, "RDR2Coop.PlayableCharacters"))
        {
            try
            {
                if (!mutex.WaitOne(2000)) throw new IOException("Another playable-character installation is running. Try again.");
            }
            catch (AbandonedMutexException) { }
            try { return InstallProfiles(gameDirectory, table, model, forcePlayerAnimations); }
            finally { mutex.ReleaseMutex(); }
        }
    }

    static (string path, string[] models) InstallProfiles(string gameDirectory, XDocument table, string model, bool forcePlayerAnimations)
    {
        ValidateFullTable(table);
        string lml = Path.Combine(gameDirectory, "lml");
        string folder = Path.Combine(lml, ModFolder);
        string target = Path.Combine(folder, DataFile);
        var profiles = PlayableProfiles(table);
        if (profiles.Length == 0) throw new InvalidDataException("This table contains no playable co-op guests.");
        if (model != null)
        {
            profiles = profiles.Where(profile => string.Equals(ModelName(profile), model, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (profiles.Length == 0) throw new InvalidDataException("This table has no playable profile for " + model + ".");
        }
        foreach (var profile in profiles)
        {
            if (forcePlayerAnimations || string.Equals(ModelName(profile), "CS_MRSADLER", StringComparison.OrdinalIgnoreCase))
                SetPlayerReloadGroup(profile, forcePlayerAnimations);
        }

        if (File.Exists(target))
        {
            if (!File.Exists(Path.Combine(folder, "install.xml")))
                throw new IOException("The co-op playable-character folder is missing its install.xml. Move the incomplete folder aside and retry.");
            XDocument current;
            using (var stream = File.OpenRead(target)) current = ReadXml(stream, target);
            ValidateFullTable(current);
            if (MergeProfiles(current, profiles)) ReplaceWithBackup(target, current);
        }
        else
        {
            if (Directory.Exists(folder))
                throw new IOException("The co-op playable-character folder is incomplete. Move it aside and retry.");
            InstallFolder(lml, folder, table);
        }
        return (target, profiles.Select(ModelName).ToArray());
    }

    static bool MergeProfiles(XDocument data, XElement[] profiles)
    {
        bool changed = false;
        foreach (XElement profile in profiles)
        {
            XElement original = FindProfile(Entries(data), ModelName(profile));
            if (XNode.DeepEquals(original, profile)) continue;
            original.ReplaceWith(new XElement(profile));
            changed = true;
        }
        return changed;
    }

    static void SetPlayerReloadGroup(XElement profile, bool force)
    {
        // CodeX and OpenIV names for the same MetaPed field. The VDL Sadie row
        // leaves it empty. Use the player group tested on a story-ped clone:
        // https://forum.cfx.re/t/weapon-clipset-guns-still-not-reloading/5232638/2
        XElement group = profile.Element("WeaponAnimationsGroup") ?? profile.Element("UNK_MEMBER_0x44F4F2CA");
        if (group == null)
        {
            if (force) throw new InvalidDataException("This profile is missing the weapon animation group field.");
            return;
        }
        if (!force && !string.IsNullOrWhiteSpace(group.Value) && FieldHash(profile, group.Name.LocalName) != ToolUtil.Joaat("sadie")) return;
        group.Value = group.Name.LocalName == "WeaponAnimationsGroup" ? "player" : "0x6F0783F5";
    }

    static XDocument ReadXml(Stream stream, string name)
    {
        try
        {
            using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
                return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException ex)
        {
            throw new InvalidDataException("Invalid model table XML in " + name, ex);
        }
    }

    static IEnumerable<XElement> Entries(XDocument data)
    {
        XElement entries = data.Element("CPedModelInfo__InitDataList")?.Element("InitDatas");
        if (entries == null)
            throw new InvalidDataException("This file is not a metapeds model list.");
        return entries.Elements("Item");
    }

    static string ModelName(XElement profile) => ((string)profile.Element("Name"))?.Trim();

    static XElement FindProfile(IEnumerable<XElement> candidates, string model)
    {
        var matches = candidates.Where(item => string.Equals(ModelName(item), model, StringComparison.OrdinalIgnoreCase))
            .Take(2).ToArray();
        if (matches.Length != 1)
            throw new InvalidDataException("The model list must contain exactly one entry named " + model + ".");
        return matches[0];
    }

    static uint? FieldHash(XElement item, string field)
    {
        string value = ((string)item?.Element(field))?.Trim();
        if (string.IsNullOrEmpty(value)) return null;
        if (!value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) return ToolUtil.Joaat(value);
        if (uint.TryParse(value.Substring(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint hash)) return hash;
        return null;
    }

    static XElement[] PlayableProfiles(XDocument data)
    {
        var entries = Entries(data);
        // The individual and combined VDL profiles use Arthur's health and ability settings.
        var player = entries.FirstOrDefault(item => string.Equals(ModelName(item), CharacterPolicy.HostModel, StringComparison.OrdinalIgnoreCase));
        uint? health = FieldHash(player, "HealthConfigHash");
        uint? ability = FieldHash(player, "AbilityType");
        if (health == null || ability == null) return Array.Empty<XElement>();

        return entries.Where(item => CharacterPolicy.NeedsDefaultOutfit(ModelName(item))
            && FieldHash(item, "HealthConfigHash") == health && FieldHash(item, "AbilityType") == ability).ToArray();
    }

    static void ValidateFullTable(XDocument data)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Entries(data))
        {
            string name = ModelName(item);
            if (string.IsNullOrEmpty(name)) throw new InvalidDataException("The base model table contains an unnamed record.");
            if (!names.Add(name)) throw new InvalidDataException("The base model table contains multiple records for " + name + ".");
        }
        if (!names.Contains(CharacterPolicy.HostModel) || !names.Contains("PLAYER_THREE")
            || !names.Any(name => name.StartsWith("A_C_HORSE_", StringComparison.OrdinalIgnoreCase))
            || !names.Any(name => name.StartsWith("A_M_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("A_F_", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("A complete model table must include both story protagonists, townspeople and horses.");
    }

    static void InstallFolder(string lml, string target, XDocument data)
    {
        string temporary = Path.Combine(lml, ModFolder + "." + Guid.NewGuid().ToString("N") + ".tmp");
        Directory.CreateDirectory(temporary);
        try
        {
            data.Save(Path.Combine(temporary, DataFile), SaveOptions.DisableFormatting);
            var manifest = new XElement("EasyInstall",
                new XElement("Name", "RDR2 Co-op Playable Characters"),
                new XElement("Author", "RDR2 Co-op"),
                new XElement("Version", "1.0"),
                new XElement("Resources", new XElement("Resource", new XElement("FileReplacement",
                    new XElement("GamePath", GamePath), new XElement("FilePath", DataFile)))));
            manifest.Save(Path.Combine(temporary, "install.xml"));
            Directory.Move(temporary, target);
        }
        finally
        {
            if (Directory.Exists(temporary)) Directory.Delete(temporary, true);
        }
    }

    static void ReplaceWithBackup(string target, XDocument data)
    {
        string stamp = Guid.NewGuid().ToString("N");
        string temporary = target + "." + stamp + ".tmp";
        try
        {
            data.Save(temporary, SaveOptions.DisableFormatting);
            File.Replace(temporary, target, target + "." + stamp + ".coop-backup");
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
