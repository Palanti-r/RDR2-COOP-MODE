using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

static class LmlInstaller
{
    // Files in the author's RDR2 Beta 11 ModLoader directory. Install the ASI last.
    internal static readonly (string name, int size, string hash)[] Files =
    {
        ("lml.ini", 108, "d1932b7eb430177ea3f00c7ad61f8cd817cff954da2a5516a153d0838a6197dd"),
        ("ModManager.Core.dll", 253440, "af7414144c9fe726bee4b8031024758cf92b25917deed41c7d76fa1a056a4a65"),
        ("ModManager.NativeInterop.dll", 5120, "9ba96b8d9df870e94ff6acb5c9a18403f4d09fd014d5d5e54d0674c2738efd0f"),
        ("NLog.dll", 803840, "a1e0d80c512ce3bff6295b886c14b5ce72c21a7aa87168a49f7ed8324a309591"),
        ("vfs.asi", 879104, "b54021d4f86b2136ef371a8ec0a8c05e98717605f27caf9c06f5893070cca918")
    };

    // A complete third-party installation wins. Never mix a partial installation
    // of another version with our DLLs or replace an existing configuration.
    internal static string[] MissingFiles(Func<string, string> resolve)
    {
        var missing = Files.Where(f => !File.Exists(resolve(f.name))).Select(f => f.name).ToArray();
        if (missing.Length != 0)
            foreach (var file in Files)
                if (file.name != "lml.ini" && !missing.Contains(file.name))
                    VerifyFile(file.name, resolve(file.name));
        return missing;
    }

    internal static void VerifyFile(string name, string path)
    {
        var file = Files.Single(f => f.name == name);
        using (var input = File.OpenRead(path))
            if (input.Length != file.size || Hash(input) != file.hash)
                throw new InvalidDataException("Different or damaged LML file: " + name + ". Back up and resolve the partial installation first.");
    }

    public static bool IsInstalled(string game) =>
        Files.All(file =>
        {
            var info = new FileInfo(Path.Combine(game, file.name));
            return info.Exists && (file.name == "lml.ini" || info.Length > 0);
        });

    const string BuiltInArchive = "CoopLmlBeta11.zip";
    public static bool HasBuiltInArchive => typeof(LmlInstaller).Assembly.GetManifestResourceInfo(BuiltInArchive) != null;

    public static void InstallBuiltIn(string game) => Install(game, null, () =>
        typeof(LmlInstaller).Assembly.GetManifestResourceStream(BuiltInArchive)
        ?? throw new InvalidDataException("This picker has no built-in LML archive."));

    public static void Install(string game, string source) => Install(game, source, () => File.OpenRead(source));

    static void Install(string game, string source, Func<Stream> openArchive)
    {
        if (!File.Exists(Path.Combine(game, "RDR2.exe")))
            throw new DirectoryNotFoundException("Choose the folder containing RDR2.exe.");
        using (var mutex = new Mutex(false, "RDR2Coop.LmlInstall"))
        {
            try
            {
                if (!mutex.WaitOne(2000)) throw new IOException("An LML installation is in progress. Try again.");
            }
            catch (AbandonedMutexException) { }
            try
            {
                if (IsInstalled(game)) return;
                if (Directory.Exists(source))
                {
                    string nested = Path.Combine(source, "ModLoader");
                    string folder = Directory.Exists(nested) ? nested : source;
                    InstallFiles(game, name => File.OpenRead(Path.Combine(folder, name)));
                }
                else
                {
                    using (var stream = openArchive())
                    using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
                        InstallFiles(game, name => OpenEntry(zip, name));
                }
            }
            finally { mutex.ReleaseMutex(); }
        }
    }

    static Stream OpenEntry(ZipArchive zip, string name)
    {
        var entries = zip.Entries.Where(entry => string.Equals(entry.FullName, "ModLoader/" + name,
            StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if (entries.Length != 1) throw new InvalidDataException("Choose the original LML Beta 11 ZIP. Expected one ModLoader/" + name + ".");
        return entries[0].Open();
    }

    static string Hash(Stream stream)
    {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    static void InstallFiles(string game, Func<string, Stream> open)
    {
        string stage = Path.Combine(game, ".coop-lml-" + Guid.NewGuid().ToString("N"));
        var installed = new List<string>();
        var missing = new List<string>();
        Directory.CreateDirectory(stage);
        try
        {
            foreach (var file in Files)
            {
                string staged = Path.Combine(stage, file.name);
                using (var input = open(file.name))
                using (var reader = new BinaryReader(input))
                using (var data = new MemoryStream(reader.ReadBytes(file.size)))
                {
                    if (data.Length != file.size || input.ReadByte() != -1 || Hash(data) != file.hash)
                        throw new InvalidDataException("Unexpected " + file.name + ". Choose an unmodified LML Beta 11 download.");
                    File.WriteAllBytes(staged, data.ToArray());
                }
                string target = Path.Combine(game, file.name);
                if (!File.Exists(target)) missing.Add(file.name);
                else if (file.name != "lml.ini")
                {
                    using (var existing = File.OpenRead(target))
                        if (Hash(existing) != file.hash)
                            throw new IOException("The game already contains a different " + file.name + ". Resolve the partial LML installation first.");
                }
            }
            Directory.CreateDirectory(Path.Combine(game, "lml"));
            foreach (string name in missing)
            {
                string target = Path.Combine(game, name);
                File.Move(Path.Combine(stage, name), target);
                installed.Add(target);
            }
        }
        catch
        {
            foreach (var path in installed) File.Delete(path);
            throw;
        }
        finally { Directory.Delete(stage, true); }
    }
}
