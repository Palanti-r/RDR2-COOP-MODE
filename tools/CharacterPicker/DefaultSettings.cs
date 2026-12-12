using System.IO;

// The repository's default INI is compiled into the launcher. The game
// still reads and writes its installed, editable copy.
internal static class DefaultSettings
{
    internal const string RelativePath = "scripts/RDR2Coop.ini";
    internal static readonly string[] StandardPaths =
        { "RDR2Coop/scripts/RDR2Coop.ini", "RDR2Coop/RDR2Coop.ini", RelativePath };

    internal static Stream Open() =>
        typeof(DefaultSettings).Assembly.GetManifestResourceStream("CoopSettings.ini")
        ?? throw new IOException("The launcher is missing its embedded RDR2Coop.ini.");

    internal static string ReadTemplate()
    {
        using (var reader = new StreamReader(Open()))
            return reader.ReadToEnd();
    }
}
