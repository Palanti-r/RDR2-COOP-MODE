using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

enum InstallationLoader { None, Standard, Legacy, Both }
enum InstallationSeverity { Info, Warning, Error }

sealed class InstallationFinding
{
    internal InstallationFinding(InstallationSeverity severity, string path, string message)
    {
        Severity = severity;
        Path = path;
        Message = message;
    }

    public InstallationSeverity Severity { get; }
    public string Path { get; }
    public string Message { get; }
}

sealed class InstallationReport
{
    internal InstallationReport(string gameDirectory, InstallationLoader loader, IReadOnlyList<InstallationFinding> findings)
    {
        GameDirectory = gameDirectory;
        Loader = loader;
        Findings = findings;
    }

    public string GameDirectory { get; }
    public InstallationLoader Loader { get; }
    public IReadOnlyList<InstallationFinding> Findings { get; }
}

static class InstallationDiagnostics
{
    const string StandardLoader = "RDR2Coop.asi";
    const string StandardDll = "RDR2Coop/RDR2Coop.dll";
    const string LegacyLoader = "ScriptHookRDRDotNet.asi";
    const string LegacyDll = "scripts/RDR2Coop.dll";
    const string Settings = DefaultSettings.RelativePath;
    const string NetworkLog = "scripts/RDR2Coop.Network.log";
    const string FxrPath = "RDR2Coop/runtime/host/fxr";
    const string FrameworkPath = "RDR2Coop/runtime/shared/Microsoft.NETCore.App";
    const int LogTailLimit = 64 * 1024;

    static readonly string[] StandardFiles =
    {
        StandardLoader, StandardDll,
        "RDR2Coop/RDR2Coop.Api.dll",
        "RDR2Coop/RDR2Coop.Core.dll",
        "RDR2Coop/RDR2Coop.Core.runtimeconfig.json",
        "RDR2Coop/RDR2Coop.Core.deps.json",
        "RDR2Coop/ScriptHookRDRNetAPI.dll",
        "RDR2Coop/System.Windows.Forms.dll",
        "RDR2Coop/System.Diagnostics.EventLog.dll",
        "RDR2Coop/System.Diagnostics.EventLog.Messages.dll",
        "RDR2Coop/System.Security.Permissions.dll",
        "RDR2Coop/System.Windows.Extensions.dll",
    };

    static readonly string[] CoreRuntimeFiles =
    {
        "Microsoft.NETCore.App.deps.json", "Microsoft.NETCore.App.runtimeconfig.json",
        "coreclr.dll", "hostpolicy.dll", "clrjit.dll", "System.Private.CoreLib.dll",
    };

    static readonly string[] LogFiles =
    {
        "scripts/RDR2Coop.Host.log",
        "scripts/RDR2Coop.Core.log",
        "scripts/RDR2Coop.log",
        "ScriptHookRDR2.log",
        "ScriptHookRDRDotNet.log",
    };

    public static InstallationReport Check(string gameDirectory)
    {
        var findings = new List<InstallationFinding>();
        if (!TryDirectory(gameDirectory, out string directory))
        {
            findings.Add(new InstallationFinding(InstallationSeverity.Error, gameDirectory ?? "",
                "Choose the game folder containing RDR2.exe."));
            return new InstallationReport(gameDirectory ?? "", InstallationLoader.None, findings.AsReadOnly());
        }

        Require(directory, "RDR2.exe", findings);
        bool standard = HasStandardLoader(directory);
        bool legacyHook = File.Exists(Under(directory, LegacyLoader));
        bool legacyMod = File.Exists(Under(directory, LegacyDll));
        bool legacy = standard ? legacyMod && legacyHook : legacyMod || legacyHook;
        var loader = standard
            ? (legacy ? InstallationLoader.Both : InstallationLoader.Standard)
            : (legacy ? InstallationLoader.Legacy : InstallationLoader.None);

        Require(directory, "ScriptHookRDR2.dll", findings);
        if (standard)
        {
            foreach (string file in LmlInstaller.Files.Select(f => f.name).Concat(PlayableNpcProfiles.PackageFiles))
                if (!HasContents(Under(directory, file)))
                    findings.Add(new InstallationFinding(InstallationSeverity.Warning, file,
                        "Guest profile support is incomplete. Close RDR2 and copy the missing file from the full ZIP."));
        }
        if (!HasContents(Under(directory, "dinput8.dll")))
        {
            if (HasContents(Under(directory, "version.dll")))
                findings.Add(new InstallationFinding(InstallationSeverity.Warning, "version.dll",
                    "The usual ASI loader dinput8.dll is missing. Confirm that version.dll is an ASI loader."));
            else
                Require(directory, "dinput8.dll", findings);
        }

        if (loader == InstallationLoader.None)
            findings.Add(new InstallationFinding(InstallationSeverity.Error, StandardLoader,
                "No installed co-op loader found. Copy the contents of the extracted RDR2-Coop folder beside RDR2.exe."));

        if (standard && legacyMod && legacyHook)
            findings.Add(new InstallationFinding(InstallationSeverity.Warning, LegacyDll,
                "Both loaders are installed. The standard loader defers to this legacy copy. Run the installer to switch to the standard loader."));
        else if (standard && legacyMod)
            findings.Add(new InstallationFinding(InstallationSeverity.Warning, LegacyDll,
                "A leftover legacy copy is present. The standard loader ignores it while ScriptHookRDRDotNet.asi is disabled."));
        else if (standard && legacyHook)
            findings.Add(new InstallationFinding(InstallationSeverity.Warning, LegacyLoader,
                "The legacy loader is active alongside the standard loader. This can prevent compatibility with scripts such as enRage."));

        if (standard)
        {
            foreach (string file in StandardFiles) Require(directory, file, findings);
            CheckRuntime(directory, findings);
            foreach (string file in new[] { "RDR2CoopVoice.exe", "RDR2CoopVoice.exe.config", "mumble-server.exe" })
            {
                string path = "RDR2Coop/Voice/" + file;
                if (!HasContents(Under(directory, path)))
                    findings.Add(new InstallationFinding(InstallationSeverity.Warning, path,
                        "Voice component missing or empty. Repair the installation with Check for updates."));
            }
            if (File.Exists(Under(directory, "RDR2Coop/backup/hostworld-joined.txt")))
                findings.Add(new InstallationFinding(InstallationSeverity.Warning, "Story save recovery",
                    "Recover your own save in Story Mode before updating or uninstalling."));
            if (File.Exists(Under(directory, "RDR2Coop/RDR2Coop.dll.new")))
                findings.Add(new InstallationFinding(InstallationSeverity.Warning, "Pending update",
                    "Restart the game to finish the pending mod update before using the launcher updater."));
            if (File.Exists(Under(directory, "scripts/NemesisMod.dll")))
            {
                foreach (string name in new[] { "patch.txt", "NemesisMod.coop.patch" })
                {
                    string patch = "RDR2Coop/enrage-coop-patch/" + name;
                    if (!HasContents(Under(directory, patch)))
                        findings.Add(new InstallationFinding(InstallationSeverity.Warning, patch,
                            "The optional enRage co-op patch is incomplete. enRage can run without the co-op link."));
                }
            }
        }

        if (legacy)
        {
            Require(directory, LegacyLoader, findings);
            Require(directory, LegacyDll, findings);
            Require(directory, "ScriptHookRDRNetAPI.dll", findings);
        }

        CheckSettings(directory, standard && !legacy, findings);
        if (!findings.Any(finding => finding.Severity == InstallationSeverity.Error))
            findings.Add(new InstallationFinding(InstallationSeverity.Info, "",
                "Essential installed co-op files are present. Start Story Mode and check the logs if the mod still does not load."));

        return new InstallationReport(directory, loader, findings.AsReadOnly());
    }

    public static InstallationReport CheckIni(string iniPath) => Check(GameDirectoryForIni(iniPath));

    public static string GameDirectoryForIni(string iniPath)
    {
        string directory;
        try { directory = Path.GetDirectoryName(Path.GetFullPath(iniPath)); }
        catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is IOException)
        {
            return null;
        }

        // The INI can be under scripts or beside the managed DLL.
        for (int depth = 0; depth < 2 && directory != null && !File.Exists(Under(directory, "RDR2.exe")); depth++)
        {
            string name = Path.GetFileName(directory);
            if (!string.Equals(name, "scripts", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(name, "RDR2Coop", StringComparison.OrdinalIgnoreCase)) break;
            directory = Path.GetDirectoryName(directory);
        }

        return directory;
    }

    // Only bootstrap settings in a confirmed game directory. Publish a complete
    // template atomically and never replace settings created by a concurrent start.
    public static string EnsureActiveIni(string gameDirectory)
    {
        if (!TryDirectory(gameDirectory, out string directory) || !File.Exists(Under(directory, "RDR2.exe")))
            throw new IOException("Choose the folder containing RDR2.exe.");
        string existing = FindActiveIni(directory);
        if (existing != null) return existing;

        bool legacy = File.Exists(Under(directory, LegacyLoader)) && File.Exists(Under(directory, LegacyDll));
        string target = Under(directory, !legacy && HasStandardLoader(directory)
            ? DefaultSettings.StandardPaths[0] : Settings);
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        string temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var input = DefaultSettings.Open())
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                input.CopyTo(output);
            existing = FindActiveIni(directory);
            if (existing != null) return existing;
            try { File.Move(temp, target); }
            catch (IOException) when (File.Exists(target)) { }
            return FindActiveIni(directory) ?? throw new IOException("Could not locate the new settings.");
        }
        finally { File.Delete(temp); }
    }

    public static string FindActiveIni(string gameDirectory)
    {
        if (!TryDirectory(gameDirectory, out string directory)) return null;
        bool activeLegacy = File.Exists(Under(directory, LegacyLoader)) && File.Exists(Under(directory, LegacyDll));
        string relative = SettingsPath(directory, HasStandardLoader(directory) && !activeLegacy);
        return relative == null ? null : Under(directory, relative);
    }

    public static string ReadRecentLog(string gameDirectory, int maxLines = 40)
    {
        if (!TryDirectory(gameDirectory, out string directory))
            return "Choose the game folder containing RDR2.exe to view logs.";

        int limit = Math.Max(1, Math.Min(200, maxLines));
        var result = new StringBuilder();
        bool hasCoopLog = false;
        foreach (string log in LogFiles)
        {
            string contents = ReadLog(directory, log, limit);
            if (contents == null) continue;
            if (log.StartsWith("scripts/", StringComparison.Ordinal)) hasCoopLog = true;
            if (result.Length > 0) result.AppendLine().AppendLine();
            result.Append(contents);
        }

        if (result.Length == 0) return "No RDR2 Co-op or ScriptHook logs were found. Start Story Mode to generate them.";
        if (!hasCoopLog)
            result.Insert(0, "No RDR2 Co-op logs were found. Check the installation if they still do not appear after starting Story Mode."
                + Environment.NewLine + Environment.NewLine);
        return result.ToString();
    }

    public static string ReadRecentNetworkLog(string gameDirectory, int maxLines = 80)
    {
        return TryDirectory(gameDirectory, out string directory)
            ? ReadLog(directory, NetworkLog, Math.Max(1, Math.Min(200, maxLines)))
            : null;
    }

    static string ReadLog(string directory, string relative, int maxLines)
    {
        string path = Under(directory, relative);
        if (!File.Exists(path)) return null;
        try
        {
            string modified = File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm:ss");
            string tail = ReadTail(path, maxLines);
            return relative + " (last modified " + modified + ")" + Environment.NewLine
                + (tail.Length == 0 ? "This log is empty." : tail);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            return relative + Environment.NewLine + "This log could not be read. It may have moved or be locked by the game.";
        }
    }

    static void CheckRuntime(string directory, List<InstallationFinding> findings)
    {
        string fxr = Under(directory, FxrPath);
        if (Directory.Exists(fxr))
        {
            // The native loader selects the last folder by name, including a partial newer copy.
            string selected = Subdirectories(fxr, FxrPath, findings).OrderBy(name => name, StringComparer.Ordinal).LastOrDefault();
            if (selected != null)
                Require(directory, FxrPath + "/" + selected + "/hostfxr.dll", findings);
            else
                Missing(FxrPath, findings, "No hostfxr version folder found. Reinstall the bundled .NET runtime.");
        }
        else
            Missing(FxrPath, findings, "The bundled .NET hostfxr folder is missing.");

        string shared = Under(directory, FrameworkPath);
        string version = Directory.Exists(shared)
            ? Subdirectories(shared, FrameworkPath, findings)
                .Where(name => Version.TryParse(name, out Version parsed) && parsed.Major == 9)
                .OrderBy(name => new Version(name)).LastOrDefault()
            : null;
        if (version == null)
        {
            Missing(FrameworkPath, findings, "No .NET 9 shared framework found. Reinstall the bundled runtime.");
            return;
        }

        string prefix = FrameworkPath + "/" + version + "/";
        foreach (string file in CoreRuntimeFiles) Require(directory, prefix + file, findings);
    }

    static void CheckSettings(string directory, bool standard, List<InstallationFinding> findings)
    {
        string selected = SettingsPath(directory, standard);
        if (selected == null)
            Require(directory, Settings, findings);
        else
        {
            Require(directory, selected, findings);
            try
            {
                var ini = RDR2Coop.Net.Ini.Load(Under(directory, selected));
                var profile = ConnectionProfiles.Load(ini);
                bool ValidPort(string value) => int.TryParse(value, out int port) && port > 0 && port <= 65535;
                string game = profile.Hosting ? profile.HostPort : profile.GuestPort;
                string voice = ini.Get("Voice", "Port", "64738");
                bool remote = ini.Get("Voice", "ServerMode", "Local").Equals("Remote", StringComparison.OrdinalIgnoreCase);
                void Warn(string name, string message) => findings.Add(new InstallationFinding(InstallationSeverity.Warning, name, message));
                if (!ValidPort(game)) Warn("Game port", "Set a UDP port from 1 to 65535 in Connection.");
                if (!ValidPort(voice)) Warn("Voice port", "Set a voice port from 1 to 65535 in Connection.");
                if (remote && string.IsNullOrWhiteSpace(ini.Get("Voice", "ServerAddress", "")))
                    Warn("Voice address", "Set a custom voice address or follow the game server.");
                if (profile.Hosting && string.IsNullOrWhiteSpace(profile.HostPassword))
                    Warn("Room password", "Set a password before hosting.");
                if (profile.Hosting && !remote && ValidPort(game) && ValidPort(voice) && int.Parse(game) == int.Parse(voice)
                    && ini.Get("Voice", "HostVoice", "Yes").Equals("Yes", StringComparison.OrdinalIgnoreCase))
                    Warn("Voice port conflict", "Use separate ports for game and managed voice.");
                if (profile.LauncherHost)
                    findings.Add(new InstallationFinding(InstallationSeverity.Info, "Local server", "Start the relay in Connection before launching Story Mode."));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                findings.Add(new InstallationFinding(InstallationSeverity.Warning, selected, "Could not read connection settings."));
            }
            if (selected != Settings)
                findings.Add(new InstallationFinding(InstallationSeverity.Warning, selected,
                    "The mod loads this settings file before scripts/RDR2Coop.ini. Select it to edit the active settings."));
        }
    }

    static string SettingsPath(string directory, bool standard)
    {
        string[] paths = standard
            ? DefaultSettings.StandardPaths
            : new[] { "scripts/scripts/RDR2Coop.ini", Settings };
        return paths.FirstOrDefault(path => File.Exists(Under(directory, path)));
    }

    static bool HasStandardLoader(string directory) =>
        File.Exists(Under(directory, StandardLoader)) || Directory.Exists(Under(directory, "RDR2Coop"));

    static string[] Subdirectories(string path, string relative, List<InstallationFinding> findings)
    {
        try
        {
            return Directory.GetDirectories(path).Select(Path.GetFileName).Where(name => !name.StartsWith(".")).ToArray();
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            findings.Add(new InstallationFinding(InstallationSeverity.Error, relative,
                "Could not read this runtime folder. Check its permissions and contents."));
            return Array.Empty<string>();
        }
    }

    static void Require(string directory, string relative, List<InstallationFinding> findings)
    {
        if (HasContents(Under(directory, relative))) return;
        Missing(relative, findings, "Required file is missing, empty, or unreadable.");
    }

    static void Missing(string relative, List<InstallationFinding> findings, string message)
    {
        findings.Add(new InstallationFinding(InstallationSeverity.Error, relative, message));
    }

    static string Under(string directory, string relative) =>
        Path.Combine(directory, relative.Replace('/', Path.DirectorySeparatorChar));

    static bool TryDirectory(string value, out string directory)
    {
        directory = null;
        if (string.IsNullOrWhiteSpace(value)) return false;
        try { directory = Path.GetFullPath(value); }
        catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is IOException)
        {
            return false;
        }
        return Directory.Exists(directory);
    }

    static bool HasContents(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists && file.Length > 0;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            return false;
        }
    }

    static string ReadTail(string path, int limit)
    {
        using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            long length = file.Length;
            int count = (int)Math.Min(length, LogTailLimit);
            bool truncated = length > count;
            file.Seek(length - count, SeekOrigin.Begin);
            var bytes = new byte[count];
            int offset = 0;
            while (offset < bytes.Length)
            {
                int read = file.Read(bytes, offset, bytes.Length - offset);
                if (read == 0) break;
                offset += read;
            }

            using (var memory = new MemoryStream(bytes, 0, offset))
            using (var reader = new StreamReader(memory, Encoding.UTF8, !truncated))
            {
                string first = truncated ? reader.ReadLine() : null;
                if (truncated && reader.EndOfStream) return first ?? "";
                var lines = new Queue<string>();
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (lines.Count == limit) lines.Dequeue();
                    lines.Enqueue(line);
                }
                return string.Join(Environment.NewLine, lines);
            }
        }
    }
}
