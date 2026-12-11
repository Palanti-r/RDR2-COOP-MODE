using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

// Public entry point for the Windows PowerShell worker. It loads the picker from bytes
// after the UI exits, so the installed executable can be deleted without leaving a helper.
public static class RDR2CoopUninstall
{
    const string Picker = "RDR2-COOP.exe";
    const string LegacyPicker = "RDR2CoopCharacterPicker.exe";
    const string Profiles = "lml/RDR2CoopPlayableCharacters";
    static readonly string[] SettingsFolders = { "", "scripts/", "scripts/scripts/", "RDR2Coop/", "RDR2Coop/scripts/" };
    static readonly string[] SettingsFiles =
    {
        "RDR2Coop.ini", "RDR2Coop.character", "RDR2Coop.log", "RDR2Coop.Host.log", "RDR2Coop.Core.log",
        "RDR2Coop.Network.log", "RDR2Coop.Network.log.previous", "RDR2Coop.debug-request", "RDR2Coop.debug-status"
    };

    // File.Exists hides permission errors. A failed attribute check must stop the uninstall.
    static FileAttributes? Attributes(string path)
    {
        try { return File.GetAttributes(path); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    internal static void CheckLink(string path)
    {
        if ((Attributes(path).GetValueOrDefault() & FileAttributes.ReparsePoint) != 0)
            throw new IOException("This path is a link or junction. Open the real installation folder or move the link aside: " + path);
    }

    internal static string SafePath(string game, string relative)
    {
        string path = game;
        foreach (string part in relative.Split('/'))
        {
            if (part.Length == 0 || part == "." || part == ".." || part.EndsWith(".", StringComparison.Ordinal)
                || part.EndsWith(" ", StringComparison.Ordinal) || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InvalidDataException("Invalid package path: " + relative);
            path = Path.Combine(path, part);
            CheckLink(path);
        }
        return path;
    }

    static void AddGeneratedLogs(string game, string folder, string glob, string pattern, ISet<string> files)
    {
        string path = folder.Length == 0 ? game : SafePath(game, folder);
        if (!Directory.Exists(path)) return;
        foreach (string file in Directory.EnumerateFiles(path, glob))
        {
            string name = Path.GetFileName(file);
            if (Regex.IsMatch(name, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                files.Add(folder.Length == 0 ? name : folder + "/" + name);
        }
    }

    static void AddRuntimeFiles(string game, ISet<string> files)
    {
        if (!Directory.Exists(SafePath(game, "RDR2Coop"))) return;
        foreach (var name in RuntimeFiles()) files.Add(name);
    }

    internal static IEnumerable<string> RuntimeFiles()
    {
        using (var stream = typeof(RDR2CoopUninstall).Assembly.GetManifestResourceStream("CoopRuntimeFiles"))
        {
            if (stream == null) throw new InvalidDataException("Use the picker from the full Windows package to manage the bundled runtime.");
            using (var reader = new StreamReader(stream))
            {
                string name;
                while ((name = reader.ReadLine()) != null)
                {
                    if (!name.StartsWith("RDR2Coop/", StringComparison.Ordinal))
                        throw new InvalidDataException("Invalid runtime manifest.");
                    if (!name.StartsWith("RDR2Coop/backup/", StringComparison.OrdinalIgnoreCase)) yield return name;
                }
            }
        }
    }

    static bool Matches(string path, string expected)
    {
        using (var stream = File.OpenRead(path))
        using (var hash = SHA256.Create())
            return string.Equals(BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", ""), expected, StringComparison.OrdinalIgnoreCase);
    }

    static void RememberDirectories(string relative, ISet<string> directories)
    {
        int slash;
        while ((slash = relative.LastIndexOf('/')) > 0)
        {
            relative = relative.Substring(0, slash);
            if (relative == "lml" || relative == "scripts") break;
            directories.Add(relative);
        }
    }

    public static string Remove(string gameDirectory, bool removeShared)
    {
        string game = new DirectoryInfo(gameDirectory).FullName;
        for (var dir = new DirectoryInfo(game); dir != null; dir = dir.Parent) CheckLink(dir.FullName);
        if (!File.Exists(SafePath(game, "RDR2.exe"))) throw new IOException("Choose the folder containing RDR2.exe.");
        var running = Process.GetProcessesByName("RDR2");
        foreach (var process in running) process.Dispose();
        if (running.Length != 0) throw new IOException("Close RDR2 and try again.");
        if (File.Exists(SafePath(game, "RDR2Coop/backup/hostworld-joined.txt")))
            throw new IOException("A host-world save recovery is pending. Open Story Mode with co-op installed, return to your own story and close RDR2 before uninstalling.");

        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "RDR2Coop.asi", "scripts/RDR2Coop.dll", "scripts/RDR2Coop.dll.new", "RDR2Coop/RDR2Coop.dll.new",
            "scripts/RDR2Coop.missions.log", "scripts/RDR2Coop.worlddump.bin", Profiles + "/install.xml", Profiles + "/metapeds.ymt",
            LegacyPicker, LegacyPicker + ".config"
        };
        AddRuntimeFiles(game, files);
        foreach (string folder in SettingsFolders)
            foreach (string name in SettingsFiles) files.Add(folder + name);
        foreach (string folder in new[] { "", "RDR2Coop", "scripts" })
            AddGeneratedLogs(game, folder, "RDR2Coop.Debug_*.log", @"^RDR2Coop\.Debug_\d{8}_\d{6}_\d{3}\.log$", files);
        AddGeneratedLogs(game, "", "RDR2Coop.asi.old-*", @"^RDR2Coop\.asi\.old-\d+$", files);
        AddGeneratedLogs(game, "scripts/RDR2Coop.recordings", "*.log", @"^\d{8}-\d{6}\.log$", files);

        var kept = new List<string>();
        // Copy-to-game installs have no ownership history for shared third-party files.
        // Require an explicit selection and match the actual shipped bytes before removal.
        var shared = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (removeShared && (File.Exists(SafePath(game, Picker)) || files.Any(p => File.Exists(SafePath(game, p)))))
        {
            shared.Add("dinput8.dll", "956fb3765572d00f6c08bcae11e9856a00a68107464a87b6ccc6c1ffed46b88a");
            shared.Add("ScriptHookRDR2.dll", "3ac29fbe8c92b664e358f7d4f0af2ec9f1ca674885975087ef76bd98bf972a4c");
            foreach (var file in LmlInstaller.Files) shared.Add(file.name, file.hash);
            foreach (var file in CharacterCompanionInstaller.Files) shared.Add(file.path, file.hash);
        }

        // Validate every planned destination before the first deletion. Never recurse
        // through a directory supplied by the game or remove unknown runtime contents.
        foreach (string relative in files.Concat(shared.Keys).Concat(new[] { Picker, Picker + ".config" }))
        {
            string path = SafePath(game, relative);
            if (Directory.Exists(path)) throw new IOException("Expected a file at " + path);
        }
        foreach (var entry in shared)
        {
            string path = SafePath(game, entry.Key);
            if (!File.Exists(path)) continue;
            if (Matches(path, entry.Value)) files.Add(entry.Key);
            else kept.Add(entry.Key + " (different version)");
        }

        var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int removed = 0;
        foreach (string relative in files)
        {
            RememberDirectories(relative, directories);
            string path = SafePath(game, relative);
            if (!File.Exists(path)) continue;
            File.Delete(path);
            removed++;
        }
        foreach (string directory in directories.OrderByDescending(s => s.Length))
        {
            string path = SafePath(game, directory);
            if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any()) Directory.Delete(path);
        }
        foreach (string folder in new[] { "RDR2Coop", Profiles })
            if (Directory.Exists(SafePath(game, folder))) kept.Add(folder + " (backups or other files)");

        // Keep the installed launcher available for retry until all other removal succeeds.
        foreach (string relative in new[] { Picker + ".config", Picker })
        {
            string path = SafePath(game, relative);
            if (File.Exists(path)) { File.Delete(path); removed++; }
        }
        string message = removed == 0 ? "No installed co-op files found." : "Removed " + removed + " files from " + game;
        if (kept.Count > 0) message += "\n\nKept:\n" + string.Join("\n", kept);
        return message;
    }
}
