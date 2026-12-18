using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

// Called by the launcher and by the Windows worker after the installed launcher exits.
public static class ReleaseUpdate
{
    const string Repo = "Palanti-r/RDR2-COOP-MODE";
    public const string Releases = "https://github.com/" + Repo + "/releases";
    const string Prefix = "RDR2-Coop/";
    const string PlayerPackage = "RDR2-COOP-Players.zip";
    const string LegacyPackage = "RDR2-COOP.zip";

    [DataContract]
    sealed class Release
    {
        [DataMember(Name = "tag_name")] public string Tag { get; set; }
        [DataMember(Name = "prerelease")] public bool Preview { get; set; }
        [DataMember(Name = "draft")] public bool Draft { get; set; }
    }

    static void Download(string url, Stream target, long limit)
    {
        var request = (HttpWebRequest)WebRequest.Create(url);
        request.UserAgent = "RDR2-Coop-Launcher";
        request.Timeout = request.ReadWriteTimeout = 30000;
        using (var response = (HttpWebResponse)request.GetResponse())
        using (var input = response.GetResponseStream())
        {
            if (response.ResponseUri.Scheme != "https" || response.StatusCode != HttpStatusCode.OK)
                throw new IOException("Unexpected GitHub response.");
            var buffer = new byte[81920];
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                if ((limit -= read) < 0) throw new InvalidDataException("Release download too large.");
                target.Write(buffer, 0, read);
            }
        }
        target.Position = 0;
    }

    public static Version Latest()
    {
        using (var data = new MemoryStream())
        {
            Download("https://api.github.com/repos/" + Repo + "/releases/latest", data, 2097152);
            var release = (Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(data);
            if (release.Draft || release.Preview || !Regex.IsMatch(release.Tag ?? "", @"\Av[0-9]+\.[0-9]+\.[0-9]+\z"))
                throw new InvalidDataException("GitHub did not return a stable release.");
            return Version.Parse(release.Tag.Substring(1));
        }
    }

    static string Digest(Stream input)
    {
        using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "");
    }

    internal static string PackageChecksum(string sums, out string package)
    {
        // Prior releases published only the legacy archive. New releases keep
        // that name for older launchers that require an .exe.config entry.
        package = PlayerPackage;
        Match Checksum(string file) => Regex.Match(sums, @"(?m)^([a-fA-F0-9]{64}) [ *]" + Regex.Escape(file) + @"\r?$");
        var match = Checksum(package);
        if (!match.Success && !sums.Contains(PlayerPackage))
        {
            package = LegacyPackage;
            match = Checksum(package);
        }
        if (!match.Success) throw new InvalidDataException("The release is missing a ZIP checksum.");
        return match.Groups[1].Value;
    }

    internal static string Fetch(Version version, string destination)
    {
        string url = Releases + "/download/v" + version + "/";
        using (var data = new MemoryStream())
        using (var reader = new StreamReader(data))
        {
            Download(url + "SHA256SUMS.txt", data, 16384);
            string expected = PackageChecksum(reader.ReadToEnd(), out string package);
            return FetchChecked(url + package, destination, expected);
        }
    }

    const string MasterUrl = Releases + "/download/master-build/";

    internal sealed class MasterBuild
    {
        public Version Version { get; }
        public string Commit { get; }
        readonly string checksum;

        internal MasterBuild(string manifest)
        {
            var fields = Regex.Match(manifest, @"\A([0-9]+\.[0-9]+\.[0-9]+) ([a-f0-9]{40}) ([a-f0-9]{64})\r?\n?\z");
            if (!fields.Success || !System.Version.TryParse(fields.Groups[1].Value, out var version))
                throw new InvalidDataException("Invalid GitHub master build information.");
            Version = version;
            Commit = fields.Groups[2].Value;
            checksum = fields.Groups[3].Value;
        }

        internal string Fetch(string destination) =>
            FetchChecked(MasterUrl + LegacyPackage + "?commit=" + Commit, destination, checksum);
    }

    internal static MasterBuild LatestMaster()
    {
        using (var data = new MemoryStream())
        {
            try { Download(MasterUrl + "master-build.txt", data, 512); }
            catch (WebException ex) when ((ex.Response as HttpWebResponse)?.StatusCode == HttpStatusCode.NotFound)
            {
                ex.Response.Dispose();
                throw new IOException("No tested master build is available yet. Try again later or check stable releases.");
            }
            using (var reader = new StreamReader(data)) return new MasterBuild(reader.ReadToEnd());
        }
    }

    static string FetchChecked(string url, string destination, string expected)
    {
        using (var zip = new FileStream(destination, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
        {
            Download(url, zip, 256L << 20);
            if (!Digest(zip).Equals(expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("ZIP checksum mismatch. No files changed. Check for updates again.");
        }
        return expected;
    }

    static bool Managed(string name)
    {
        if (name == "RDR2-COOP.exe" || name == "RDR2Coop.asi") return true;
        return name.StartsWith("RDR2Coop/", StringComparison.Ordinal)
            && !name.StartsWith("RDR2Coop/backup/", StringComparison.OrdinalIgnoreCase)
            && !name.EndsWith(".ini", StringComparison.OrdinalIgnoreCase)
            && !name.EndsWith(".character", StringComparison.OrdinalIgnoreCase)
            && !name.EndsWith(".log", StringComparison.OrdinalIgnoreCase);
    }

    public static string Apply(string game, string path, string checksum, string version)
    {
        game = Path.GetFullPath(game);
        for (var dir = new DirectoryInfo(game); dir != null; dir = dir.Parent)
            RDR2CoopUninstall.CheckLink(dir.FullName);
        string Target(string name) => RDR2CoopUninstall.SafePath(game, name);
        if (!File.Exists(Target("RDR2.exe")) || !File.Exists(Target("RDR2Coop/RDR2Coop.dll")))
            throw new IOException("Choose a standard co-op installation. For a fresh install, copy the contents of RDR2-Coop beside RDR2.exe.");
        if (File.Exists(Target("RDR2Coop/backup/hostworld-joined.txt")))
            throw new IOException("Recover your host-world save in Story Mode before updating.");
        if (File.Exists(Target("scripts/RDR2Coop.dll")) || File.Exists(Target("scripts/RDR2Coop.dll.new"))
            || File.Exists(Target("RDR2Coop/RDR2Coop.dll.new")))
            throw new IOException("Resolve the legacy or pending mod update before continuing.");

        using (var input = File.OpenRead(path))
        {
            if (!Digest(input).Equals(checksum, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Update checksum mismatch.");
            input.Position = 0;
            using (var zip = new ZipArchive(input, ZipArchiveMode.Read))
            {
                var metadata = zip.GetEntry(Prefix + "VERSION.txt");
                if (metadata == null || metadata.Length > 64) throw new InvalidDataException("Missing release version.");
                using (var reader = new StreamReader(metadata.Open()))
                    if (reader.ReadToEnd().Trim() != version) throw new InvalidDataException("Wrong release version.");

                var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
                var missingLoader = zip.Entries.Any(e => e.FullName == Prefix + "vfs.asi")
                    ? LmlInstaller.MissingFiles(Target) : Array.Empty<string>();
                bool seedProfiles = PlayableNpcProfiles.MissingFrom(Target);
                long remaining = 768L << 20;
                foreach (var entry in zip.Entries)
                {
                    if (entry.Name.Length == 0 || !entry.FullName.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                    string name = entry.FullName.Substring(Prefix.Length);
                    if (!Managed(name) && !missingLoader.Contains(name) && !(seedProfiles && Array.IndexOf(PlayableNpcProfiles.PackageFiles, name) >= 0)) continue;
                    if ((remaining -= entry.Length) < 0 || entries.ContainsKey(name) || Directory.Exists(Target(name)))
                        throw new InvalidDataException("Invalid package entry: " + name);
                    entries.Add(name, entry);
                }
                foreach (var required in new[] { "RDR2Coop/RDR2Coop.dll", "RDR2Coop.asi", "RDR2-COOP.exe" })
                    if (!entries.ContainsKey(required)) throw new InvalidDataException("Missing " + required);

                if (!missingLoader.All(entries.ContainsKey)) throw new InvalidDataException("Incomplete LML package.");
                if (seedProfiles && PlayableNpcProfiles.PackageFiles.Any(entries.ContainsKey)
                    && !PlayableNpcProfiles.PackageFiles.All(entries.ContainsKey))
                    throw new InvalidDataException("Incomplete guest profile package.");

                string work = Target("RDR2Coop/backup/update-" + Guid.NewGuid().ToString("N"));
                var changed = new List<string>();
                var undo = new Stack<Action>();
                try
                {
                    foreach (var item in entries)
                    {
                        string target = Target(item.Key);
                        if (missingLoader.Contains(item.Key) && File.Exists(target))
                            throw new IOException("LML installation changed during update. Retry the update.");
                        if (File.Exists(target))
                        {
                            using (var old = File.OpenRead(target))
                            using (var next = item.Value.Open())
                                if (old.Length == item.Value.Length && Digest(old) == Digest(next)) continue;
                        }
                        string staged = RDR2CoopUninstall.SafePath(work, "new/" + item.Key);
                        Directory.CreateDirectory(Path.GetDirectoryName(staged));
                        using (var output = new FileStream(staged, FileMode.CreateNew))
                        using (var source = item.Value.Open()) source.CopyTo(output);
                        if (missingLoader.Contains(item.Key)) LmlInstaller.VerifyFile(item.Key, staged);
                        changed.Add(item.Key);
                    }
                    var running = Process.GetProcessesByName("RDR2");
                    foreach (var process in running) process.Dispose();
                    if (running.Length > 0) throw new IOException("Close RDR2 before updating.");
                    foreach (string name in changed)
                    {
                        string target = Target(name);
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        if (File.Exists(target))
                        {
                            if (missingLoader.Contains(name) || Array.IndexOf(PlayableNpcProfiles.PackageFiles, name) >= 0)
                                throw new IOException("Shared files changed during update. Retry the update.");
                            string backup = RDR2CoopUninstall.SafePath(work, "previous/" + name);
                            Directory.CreateDirectory(Path.GetDirectoryName(backup));
                            File.Move(target, backup);
                            undo.Push(() => File.Move(backup, target));
                        }
                        File.Move(RDR2CoopUninstall.SafePath(work, "new/" + name), target);
                        undo.Push(() => File.Delete(target));
                    }
                }
                catch
                {
                    bool failed = false;
                    foreach (var restore in undo)
                        try { restore(); } catch (IOException) { failed = true; } catch (UnauthorizedAccessException) { failed = true; }
                    if (failed) throw new IOException("Rollback incomplete. Recover files from " + work);
                    throw;
                }
                finally
                {
                    string staged = Path.Combine(work, "new");
                    try { if (Directory.Exists(staged)) Directory.Delete(staged, true); }
                    catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
                return "Co-op v" + version + " — updated " + changed.Count + " files. Settings and shared loaders kept."
                    + (Directory.Exists(Path.Combine(work, "previous")) ? "\nPrevious files: " + work : "");
            }
        }
    }
}
