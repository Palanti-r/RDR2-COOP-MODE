namespace RDR2Coop.Net
{
    // Windows virtual-key codes, independent of the two loaders' Keys enums.
    internal static class ShortcutRules
    {
        public static string Validate(string action, int key, bool modified, bool hasStatus,
                                      bool hasBrowser, string conflict)
        {
            if (modified) return "Use a single key without modifiers.";
            bool status = action == "ShowStatus", browser = action == "ServerBrowser";
            if (key == 0)
            {
                if ((status && !hasBrowser) || (browser && !hasStatus))
                    return "Keep a shortcut to open the menu.";
                return null;
            }
            if (key == 0x77) return "F8 is reserved for the console.";
            if (key == 'Y' || key == 'N') return "Y and N answer invitations.";
            if ((status || browser) && (key == 'Q' || key == 'E' || key == 'F' || key == 'R'))
                return "That key controls the session menu.";
            bool supported = (key >= 'A' && key <= 'Z') || (key >= '0' && key <= '9')
                || (key >= 0x60 && key <= 0x69) || (key >= 0x70 && key <= 0x7B);
            if (!supported) return "Use a letter, digit or function key.";
            if (conflict != null) return "Already assigned to " + conflict + ".";
            return null;
        }
    }
}
