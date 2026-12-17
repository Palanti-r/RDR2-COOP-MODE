using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

// Fresh install or repair of missing files; never overwrites existing files.
public static class CoopInstaller
{
    static string Safe(string root, string relative) => RDR2CoopUninstall.SafePath(root, relative);

    static string Root(string path)
    {
        var info = new DirectoryInfo(path);
        for (var dir = info; dir != null; dir = dir.Parent) RDR2CoopUninstall.CheckLink(dir.FullName);
        if (!info.Exists) throw new DirectoryNotFoundException(info.FullName);
        return info.FullName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
    }

    internal static bool Same(string left, string right)
    {
        using (var hash = SHA256.Create())
        using (var a = File.OpenRead(left))
        using (var b = File.OpenRead(right))
            return hash.ComputeHash(a).SequenceEqual(hash.ComputeHash(b));
    }

    public static string Install(string packageDirectory, string gameDirectory)
    {
        string source = Root(packageDirectory), game = Root(gameDirectory);
        if (game.StartsWith(source, StringComparison.OrdinalIgnoreCase) || source.StartsWith(game, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Extract the full package into a separate folder outside the game.");
        if (!File.Exists(Safe(game, "RDR2.exe"))) throw new IOException("Choose the folder containing RDR2.exe.");
        var running = Process.GetProcessesByName("RDR2");
        foreach (var process in running) process.Dispose();
        if (running.Length != 0) throw new IOException("Close RDR2 before installing.");
        if (File.Exists(Safe(game, "RDR2Coop/backup/hostworld-joined.txt")))
            throw new IOException("Recover your host-world save in Story Mode before installing.");
        if (File.Exists(Safe(game, "scripts/RDR2Coop.dll")) || File.Exists(Safe(game, "scripts/RDR2Coop.dll.new"))
            || File.Exists(Safe(game, "RDR2Coop/RDR2Coop.dll.new")))
            throw new IOException("An older or pending co-op loader is present. Back it up and follow the manual update instructions.");

        var keepExisting = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "dinput8.dll", "ScriptHookRDR2.dll", DefaultSettings.RelativePath };
        // Any supported modern INI takes precedence over creating a new one.
        bool seedSettings = !DefaultSettings.StandardPaths.Any(relative => File.Exists(Safe(game, relative)));
        if (seedSettings)
        {
            using (var defaults = DefaultSettings.Open())
            {
                if (defaults.Length == 0) throw new IOException("The embedded RDR2Coop.ini is empty.");
            }
        }
        var runtime = RDR2CoopUninstall.RuntimeFiles().ToArray();
        if (!runtime.Contains("RDR2Coop/RDR2Coop.dll", StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("The package runtime manifest is incomplete.");
        var missingLoader = LmlInstaller.MissingFiles(name => Safe(game, name));
        var files = new[] { "dinput8.dll", "ScriptHookRDR2.dll", "RDR2-COOP.exe", "RDR2-COOP.exe.config" }
            .Concat(runtime)
            .Concat(missingLoader)
            .Concat(PlayableNpcProfiles.MissingFrom(name => Safe(game, name))
                ? PlayableNpcProfiles.PackageFiles : Array.Empty<string>())
            .Concat(seedSettings ? new[] { DefaultSettings.RelativePath } : Array.Empty<string>())
            .Concat(new[] { "RDR2Coop.asi" }).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        // Preflight before writing. Existing settings and shared loaders are preserved.
        var planned = new List<string>();
        foreach (string relative in files)
        {
            bool embedded = relative == DefaultSettings.RelativePath;
            string from = embedded ? null : Safe(source, relative), to = Safe(game, relative);
            if (!embedded && !File.Exists(from)) throw new IOException("Package file missing: " + relative);
            if (missingLoader.Contains(relative)) LmlInstaller.VerifyFile(relative, from);
            if (Directory.Exists(to)) throw new IOException("Expected a file at " + to);
            for (var dir = new DirectoryInfo(Path.GetDirectoryName(to)); dir != null && !string.Equals(dir.FullName.TrimEnd(Path.DirectorySeparatorChar), game.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase); dir = dir.Parent)
                if (File.Exists(dir.FullName)) throw new IOException("Expected a directory at " + dir.FullName);
            if (!File.Exists(to)) planned.Add(relative);
            else if (!keepExisting.Contains(relative) && !Same(from, to))
                throw new IOException("Different co-op file already exists: " + relative + ". Back up and follow the manual update instructions.");
        }
        var created = new List<string>();
        try
        {
            foreach (string relative in planned)
            {
                string to = Safe(game, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                using (var input = relative == DefaultSettings.RelativePath
                    ? DefaultSettings.Open()
                    : File.OpenRead(Safe(source, relative)))
                using (var output = new FileStream(to, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created.Add(relative);
                    input.CopyTo(output);
                }
            }
        }
        catch
        {
            // Only roll back files created by this invocation, never user files.
            foreach (string relative in created.AsEnumerable().Reverse())
                try { File.Delete(Safe(game, relative)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
        return "Installed " + created.Count + " files. Existing settings and shared loaders were kept.";
    }
}
