using System;
using System.Collections.Generic;

namespace RDR2Coop.Net
{
    public enum GuestReloadMode { Off, NativeTask, NativeTaskAndRefill }

    // One playable story protagonist owns the host's mission logic. Guests use their own local ped.
    public static class CharacterPolicy
    {
        public const string HostModel = "PLAYER_ZERO";
        public const string DefaultGuest = "CS_CHARLESSMITH";
        public const uint ArthurHash = 0x0D7114C9u; // JOAAT("player_zero")
        public static readonly (string name, string model)[] Guests =
        {
            ("John Marston", "PLAYER_THREE"), ("Dutch van der Linde", "CS_DUTCH"),
            ("Sadie Adler", "CS_MRSADLER"), ("Charles Smith", DefaultGuest),
            ("Hosea Matthews", "CS_HOSEAMATTHEWS"),
            ("Javier Escuella", "CS_JAVIERESCUELLA"), ("Bill Williamson", "CS_BILLWILLIAMSON"),
            ("Lenny Summers", "CS_LENNY"), ("Sean MacGuire", "CS_SEAN"),
            ("Abigail Roberts", "CS_ABIGAILROBERTS"), ("Uncle", "CS_UNCLE"),
            ("Karen Jones", "CS_KAREN"), ("Mary-Beth Gaskill", "CS_MARYBETH"),
            ("Tilly Jackson", "CS_TILLY"), ("Kieran Duffy", "CS_KIERAN"),
            ("Molly O'Shea", "CS_MOLLYOSHEA"), ("Susan Grimshaw", "CS_SUSANGRIMSHAW"),
            ("Simon Pearson", "CS_MRPEARSON"), ("Leopold Strauss", "CS_LEOSTRAUSS"),
            ("Josiah Trelawny", "CS_JOSIAHTRELAWNY"),
            ("John Marston (gang)", "CS_JOHNMARSTON"), ("Jack Marston (teen)", "CS_JACKMARSTON_TEEN"),
            ("Mary Linton", "CS_MARYLINTON"),
        };

        // Keep model identifiers in config/network code; use preset names in player-facing text.
        public static string DisplayName(string model)
        {
            string key = (model ?? "").Trim();
            if (string.Equals(key, HostModel, StringComparison.OrdinalIgnoreCase)) return "Arthur Morgan";
            foreach (var preset in Guests)
                if (string.Equals(key, preset.model, StringComparison.OrdinalIgnoreCase)) return preset.name;
            return "Unknown character";
        }

        public static string GuestModel(string requested)
        {
            foreach (var preset in Guests)
                if (string.Equals(preset.model, (requested ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
                    return preset.model;
            return DefaultGuest;
        }

        // Story protagonists have their own wardrobe; only the supported NPC
        // presets need explicit MetaPed outfit initialization after a model swap.
        public static bool NeedsDefaultOutfit(string model)
        {
            foreach (var preset in Guests)
                if (string.Equals(preset.model, model, StringComparison.OrdinalIgnoreCase))
                    return preset.model.StartsWith("CS_", StringComparison.Ordinal);
            return false;
        }

        public static HashSet<string> ReadNativeOnlyReloadModels(Ini ini) =>
            // Older launcher versions populated GuestNativeReloadModels automatically.
            // Only the new, explicit opt-out may disable the guarded refill.
            ParseNativeReloadModels(ini.Get("Coop", "GuestNativeOnlyReloadModels", ""));

        public static bool NeedsGuestReloadRecovery(string model) =>
            NeedsDefaultOutfit(model) && !string.Equals(model, "CS_JOHNMARSTON", StringComparison.OrdinalIgnoreCase);

        public static HashSet<string> ParseNativeReloadModels(string models)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string value in (models ?? "").Split(','))
            {
                string model = value.Trim();
                if (NeedsGuestReloadRecovery(model)) result.Add(model);
            }
            return result;
        }

        // Older profile installs automatically listed Sadie as native-only.
        // On foot her native task can stall even when the LML profile is present.
        public static bool IsSadie(string model) =>
            string.Equals(model, "CS_MRSADLER", StringComparison.OrdinalIgnoreCase);

        public static GuestReloadMode ReloadMode(bool enabled, string guestModel, ISet<string> nativeModels)
        {
            if (!enabled || !NeedsDefaultOutfit(guestModel)) return GuestReloadMode.Off;
            return !IsSadie(guestModel) && nativeModels.Contains(guestModel) ? GuestReloadMode.NativeTask : GuestReloadMode.NativeTaskAndRefill;
        }

        public static bool UseReloadFallback(bool enabled, string guestModel, ISet<string> nativeModels) =>
            ReloadMode(enabled, guestModel, nativeModels) == GuestReloadMode.NativeTaskAndRefill;

        // Index zero is the first/default outfit in each model's own MetaPed
        // outfit list, not a shared clothing hash. Validate the native preset
        // count on the actual ped before equipping it.
        public const int DefaultOutfitPreset = 0;

        // These two NPCs were still reported broken after preset initialization.
        // Clear inherited components before equipping a complete native outfit.
        public static bool NeedsCleanOutfit(string model) =>
            string.Equals(model, "CS_JAVIERESCUELLA", StringComparison.OrdinalIgnoreCase)
            || string.Equals(model, "CS_LENNY", StringComparison.OrdinalIgnoreCase);

        public static bool HostReady(uint actualModel) => actualModel == ArthurHash;
    }
}
