using RDR2Coop.Net;

static partial class NetTests
{
    static void LiveShortcuts()
    {
        Check(ShortcutRules.Validate("Revive", 0x75, false, true, false, null) == null, "free F6");
        Check(ShortcutRules.Validate("Chat", 'T', false, true, false, "Push to talk") != null, "duplicate");
        Check(ShortcutRules.Validate("Chat", 0, false, true, false, "Disabled") == null, "disable multiple");
        Check(ShortcutRules.Validate("ShowStatus", 0, false, true, false, null) != null, "keep double press");
        Check(ShortcutRules.Validate("ServerBrowser", 0, false, false, true, null) != null, "keep direct menu");
        Check(ShortcutRules.Validate("ServerBrowser", 0, false, true, true, null) == null, "return to double press");
        Check(ShortcutRules.Validate("ShowStatus", 'Q', false, true, false, null) != null, "navigation");
        Check(ShortcutRules.Validate("Chat", 'U', true, true, false, null) != null, "modifiers");
        foreach (int reserved in new[] { 0x77, 13, 27, (int)'Y', (int)'N' })
            Check(ShortcutRules.Validate("Revive", reserved, false, true, false, null) != null, "reserved " + reserved);
    }
}
