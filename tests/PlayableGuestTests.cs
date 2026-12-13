using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using RDR2Coop.Net;

static partial class NetTests
{
    static void CheckPlayableRoster()
    {
        const string prefix = "; GuestCharacter=";
        var shipped = File.ReadLines("RDR2Coop.ini").Where(line => line.StartsWith(prefix, StringComparison.Ordinal))
            .Select(line => line.Substring(prefix.Length).Trim());
        var models = CharacterPolicy.Guests.Select(guest => guest.model).ToArray();
        var unique = new HashSet<string>(models, StringComparer.OrdinalIgnoreCase);
        Check(unique.Count == models.Length && unique.SetEquals(shipped), "menu and shipped INI list the same unique guests");
        Check(unique.Contains("PLAYER_THREE") && unique.Contains("CS_JOHNMARSTON"), "both Johns have their own preset");
        Check(!unique.Contains(CharacterPolicy.HostModel) && CharacterPolicy.HostReady(ToolUtil.Joaat("PLAYER_ZERO")), "Arthur is host-only");
        var native = CharacterPolicy.ParseNativeReloadModels(string.Join(",", models) + ",PLAYER_ZERO");
        Check(CharacterPolicy.ReloadMode(true, "PLAYER_ZERO", native) == GuestReloadMode.Off && !native.Contains("PLAYER_ZERO"), "Arthur uses the story reload");
    }

    static void CheckPlayableGuest(string model)
    {
        WithProfileGame(game =>
        {
            string ini = Path.Combine(game, "RDR2Coop.ini");
            File.WriteAllText(ini, "[Coop]\nGuestReloadFix=Yes\n");
            GuestCharacterConfig.Save(ini, model);
            string selected = CharacterPolicy.GuestModel(GuestCharacterConfig.Read(ini, CharacterPolicy.DefaultGuest));
            Check(selected == model && !CharacterPolicy.HostReady(ToolUtil.Joaat(selected)), "persisted guest selection and host role");

            var unconfigured = CharacterPolicy.ParseNativeReloadModels("");
            bool npc = model != "PLAYER_THREE";
            var defaultMode = npc && model != "CS_JOHNMARSTON" ? GuestReloadMode.NativeTaskAndRefill : GuestReloadMode.Off;
            Check(CharacterPolicy.ReloadMode(true, selected, unconfigured) == defaultMode, "default reload route");
            Check(CharacterPolicy.ReloadMode(false, selected, unconfigured) == GuestReloadMode.Off, "disabled recovery");
            var donor = ProfileRoster(true);
            if (!npc)
            {
                try { PlayableNpcProfiles.Install(game, donor, model); }
                catch (ArgumentException) { return; }
                throw new Exception("Epilogue John was accepted as an NPC profile");
            }

            var expected = ProfileRoster(false);
            SaveExistingPopulation(game, expected);
            var imported = PlayableNpcProfiles.Install(game, donor, selected);
            Check(imported.models.SequenceEqual(new[] { model }), "exactly the selected model imported");
            ProfileRow(expected, model).ReplaceWith(new XElement(ProfileRow(donor, model)));
            ProfileRow(expected, model).SetElementValue("UNK_MEMBER_0x44F4F2CA", "0x6F0783F5");
            Check(XNode.DeepEquals(expected, XDocument.Load(imported.path)), "only the selected health, animation and loadout record changed");
            Ini.Set(ini, "Coop", new Dictionary<string, string> { ["GuestNativeReloadModels"] = string.Join(",", imported.models) });
            var configured = CharacterPolicy.ReadNativeOnlyReloadModels(Ini.Load(ini));
            Check(CharacterPolicy.ReloadMode(true, selected, configured) == defaultMode, "old profile INI leaves recovery available");
            string other = model == "CS_MRSADLER" ? "CS_ABIGAILROBERTS" : "CS_MRSADLER";
            Check(CharacterPolicy.UseReloadFallback(true, other, configured), "unconfigured NPC still uses the fallback");
        });
    }

    static string SaveExistingPopulation(string game, XDocument table)
    {
        string folder = Path.Combine(game, "lml", "RDR2CoopPlayableCharacters");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "install.xml"), "<EasyInstall/>");
        string path = Path.Combine(folder, "metapeds.ymt");
        table.Save(path, SaveOptions.DisableFormatting);
        return path;
    }

    static void CheckInvalidPopulationTables()
    {
        WithProfileGame(game =>
        {
            var partial = ProfileRoster(true);
            ProfileRow(partial, "A_C_HORSE_TEST").Remove();
            ExpectProfileError(() => PlayableNpcProfiles.Install(game, partial, null), "complete model table");
            var duplicate = ProfileRoster(true);
            var guest = ProfileRow(duplicate, "CS_MRSADLER");
            guest.AddAfterSelf(new XElement(guest));
            ExpectProfileError(() => PlayableNpcProfiles.Install(game, duplicate, null), "multiple records");
            ExpectProfileError(() => PlayableNpcProfiles.Install(game, ProfileRoster(false), null), "no playable");
            Check(!Directory.Exists(Path.Combine(game, "lml")), "invalid built-in tables create no override");

            string path = SaveExistingPopulation(game, partial);
            byte[] original = File.ReadAllBytes(path);
            ExpectProfileError(() => PlayableNpcProfiles.Install(game, ProfileRoster(true), null), "complete model table");
            Check(original.SequenceEqual(File.ReadAllBytes(path)), "an incomplete already-installed table is preserved");
        });
    }

    static void CheckBuiltInProfiles()
    {
        WithProfileGame(game =>
        {
            const string sadie = "CS_MRSADLER", swanson = "CS_REVSWANSON", micah = "CS_MICAHBELL";
            const string horse = "A_C_Horse_AmericanPaint_Overo", animation = "UNK_MEMBER_0x44F4F2CA";
            var source = XDocument.Load("tools/CharacterPicker/Data/metapeds.ymt", LoadOptions.PreserveWhitespace);
            var arthur = ProfileRow(source, "PLAYER_ZERO");
            var profiled = source.Root.Element("InitDatas").Elements("Item").Where(row =>
                ((string)row.Element("Name")).StartsWith("CS_", StringComparison.OrdinalIgnoreCase)
                && (string)row.Element("HealthConfigHash") == (string)arthur.Element("HealthConfigHash")
                && (string)row.Element("AbilityType") == (string)arthur.Element("AbilityType"));
            var expected = new HashSet<string>(profiled.Select(row => (string)row.Element("Name")), StringComparer.OrdinalIgnoreCase);
            Check(expected.Remove(swanson), "Swanson has profile metadata but is excluded after an in-game failure");
            var npcGuests = CharacterPolicy.Guests.Where(g => g.model != "PLAYER_THREE").Select(g => g.model);
            Check(PlayableNpcProfiles.HasBuiltInTable && expected.SetEquals(npcGuests)
                && expected.SetEquals(PlayableNpcProfiles.BuiltInModels()), "menu and installer match the shipped NPC profiles");
            Check(!expected.Contains(micah) && CharacterPolicy.GuestModel(micah) == CharacterPolicy.DefaultGuest
                && CharacterPolicy.GuestModel(swanson) == CharacterPolicy.DefaultGuest,
                "older selections of either excluded guest fall back to the default guest");
            var result = PlayableNpcProfiles.InstallBuiltIn(game, null);
            var installed = XDocument.Load(result.path, LoadOptions.PreserveWhitespace);
            Check(expected.SetEquals(result.models), "bulk install configures all profiled guests");
            Check(expected.All(name => (string)ProfileRow(installed, name).Element(animation) == "0x6F0783F5"),
                "every profiled guest gets the player reload group");
            foreach (string name in expected) ProfileRow(source, name).SetElementValue(animation, "0x6F0783F5");
            Check(XNode.DeepEquals(source.Root, installed.Root), "every population row and field survives the first install");
            var folder = Path.GetDirectoryName(result.path);
            var mapping = XDocument.Load(Path.Combine(folder, "install.xml")).Descendants("FileReplacement").Single();
            Check((string)mapping.Element("GamePath") == "update:/x64/packs/base/data/metapeds.ymt"
                && (string)mapping.Element("FilePath") == Path.GetFileName(result.path), "the LML manifest maps the installed table");
            PlayableNpcProfiles.InstallBuiltIn(game, sadie);
            Check(Directory.GetFiles(folder, "*.coop-backup").Length == 0, "an identical install creates no backup");

            ProfileRow(installed, horse).SetElementValue("TestSetting", "custom");
            ProfileRow(installed, sadie).SetElementValue(animation, "old");
            ProfileRow(installed, "CS_DUTCH").SetElementValue(animation, "custom_group");
            installed.Save(result.path, SaveOptions.DisableFormatting);
            PlayableNpcProfiles.InstallBuiltIn(game, sadie);
            var updated = XDocument.Load(result.path);
            Check((string)ProfileRow(updated, horse).Element("TestSetting") == "custom"
                && (string)ProfileRow(updated, sadie).Element(animation) == "0x6F0783F5"
                && (string)ProfileRow(updated, "CS_DUTCH").Element(animation) == "custom_group"
                && Directory.GetFiles(folder, "*.coop-backup").Length == 1, "the selected guest updates while unrelated rows survive");
            PlayableNpcProfiles.InstallBuiltIn(game, null);
            var bulk = XDocument.Load(result.path);
            Check((string)ProfileRow(bulk, "CS_DUTCH").Element(animation) == "0x6F0783F5"
                && (string)ProfileRow(bulk, horse).Element("TestSetting") == "custom"
                && Directory.GetFiles(folder, "*.coop-backup").Length == 2, "a later bulk install upgrades every guest row");
        });
    }

    static void CheckReloadGroupUpgrade()
    {
        const string model = "CS_MRSADLER", openIv = "UNK_MEMBER_0x44F4F2CA", codeX = "WeaponAnimationsGroup";
        foreach (var sample in new (string field, string before, string after)[] {
            (openIv, "", "0x6F0783F5"), (openIv, "0x6D88F1BE", "0x6F0783F5"), (openIv, "0x6F0783F5", "0x6F0783F5"),
            (codeX, "SADIE", "player"), (codeX, "", "player"), (codeX, "custom_group", "player"), (codeX, "player", "player") })
        {
            WithProfileGame(game =>
            {
                var previous = ProfileRoster(true);
                XElement field = ProfileRow(previous, model).Element(openIv);
                field.Name = sample.field;
                field.Value = sample.before;
                string existing = SaveExistingPopulation(game, previous);
                string folder = Path.GetDirectoryName(existing);
                byte[] original = File.ReadAllBytes(existing);
                PlayableNpcProfiles.Install(game, new XDocument(previous), model);
                field.Value = sample.after;
                Check(XNode.DeepEquals(previous, XDocument.Load(existing)), "the selected guest's weapon animation field is upgraded");
                PlayableNpcProfiles.Install(game, new XDocument(previous), model);
                var backups = Directory.GetFiles(folder, "*.coop-backup");
                Check(backups.Length == (sample.before == sample.after ? 0 : 1), "repeat installation is idempotent");
                if (backups.Length == 1) Check(original.SequenceEqual(File.ReadAllBytes(backups[0])), "original table backed up");
            });
        }
    }

    static XElement ProfileRow(XDocument table, string model) =>
        table.Root.Element("InitDatas").Elements("Item").Single(row => string.Equals((string)row.Element("Name"), model, StringComparison.OrdinalIgnoreCase));

    static void CheckReloadGroupAppliesToEveryGuest()
    {
        WithProfileGame(game =>
        {
            const string field = "UNK_MEMBER_0x44F4F2CA";
            var donor = ProfileRoster(true);
            ProfileRow(donor, "CS_DUTCH").SetElementValue(field, "custom_group");
            SaveExistingPopulation(game, ProfileRoster(false));
            var result = PlayableNpcProfiles.Install(game, new XDocument(donor), null);
            var installed = XDocument.Load(result.path);
            Check(CharacterPolicy.Guests.Where(guest => guest.model != "PLAYER_THREE")
                    .All(guest => (string)ProfileRow(installed, guest.model).Element(field) == "0x6F0783F5"),
                "every profiled guest gets the player reload group");
            Check((string)ProfileRow(installed, "PLAYER_ZERO").Element(field) == "PLAYER_ZERO"
                    && (string)ProfileRow(installed, "PLAYER_THREE").Element(field) == "PLAYER_THREE"
                    && (string)ProfileRow(installed, "A_C_HORSE_TEST").Element(field) == "A_C_HORSE_TEST",
                "story and non-guest rows keep their animation field");
            var missing = new XDocument(donor);
            ProfileRow(missing, "CS_DUTCH").Element(field).Remove();
            PlayableNpcProfiles.Install(game, missing, "CS_DUTCH");
            Check((string)ProfileRow(XDocument.Load(result.path), "CS_DUTCH").Element(field) == null,
                "a profile row without the field installs without failing");
        });
    }

    static XDocument ProfileRoster(bool playable)
    {
        var otherModels = new[] { "PLAYER_ZERO", "MP_FEMALE", "A_M_M_ValTownfolk_01", "A_C_HORSE_TEST" };
        var rows = new XElement("InitDatas");
        foreach (string model in CharacterPolicy.Guests.Select(guest => guest.model).Concat(otherModels))
        {
            bool player = model == "PLAYER_ZERO";
            bool imported = playable && model.StartsWith("CS_", StringComparison.Ordinal);
            rows.Add(new XElement("Item", new XElement("Name", model),
                new XElement("HealthConfigHash", player ? "HEALTH_SP_PLAYER" : imported ? "0xBACA8EF9" : "HEALTH_GANG_COMPANION"),
                new XElement("AbilityType", player || imported ? "0xBB07433E" : "SAT_NONE"),
                new XElement("UNK_MEMBER_0x44F4F2CA", imported ? "" : model),
                new XElement("DefaultWeaponLoadout", (imported ? "playable_" : "stock_") + model)));
        }
        return new XDocument(new XElement("CPedModelInfo__InitDataList", rows));
    }

    static void WithProfileGame(Action<string> test)
    {
        string game = Path.Combine(Path.GetTempPath(), "coop-guest-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(game);
        try
        {
            File.WriteAllText(Path.Combine(game, "RDR2.exe"), "");
            File.WriteAllText(Path.Combine(game, "vfs.asi"), "");
            test(game);
        }
        finally { Directory.Delete(game, true); }
    }

    static void ExpectProfileError(Action import, string reason)
    {
        try { import(); }
        catch (InvalidDataException ex)
        {
            Check(ex.Message.Contains(reason), "unexpected import failure: " + ex.Message);
            return;
        }
        throw new Exception("expected an import failure: " + reason);
    }
}
