using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

// Experimental companion data from the user's original VDL archive.
// No third-party data is bundled: accept only the verified original files.
static class CharacterCompanionInstaller
{
    const string Prefix = "lml/replace/update_1/common/data/";
    internal static readonly (string path, int size, string hash)[] Files =
    {
        (Prefix + "ai/conditionalanims.meta", 1392011, "dce56a2def26ff71ca04ca0de78889ff69ce1b3d71c97589f83a14d273e6e08a"),
        (Prefix + "ai/scenarios/conditionalanims/amb_camp_CA.meta", 1264965, "a1966bf42992753e48c618dd361b5450d976c6547fc6971017c2fa52da5a0844"),
        (Prefix + "ai/scenarios/conditionalanims/amb_misc_CA.meta", 648555, "7a8f56b6e6f29782725d3fea88da8de4c5d379ce84f311c8d2d3a6e76bc65fa1"),
        (Prefix + "ai/scenarios/conditionalanims/amb_rest_CA.meta", 2170339, "f7fece73659fdcdd01d2df73e256a513babc38aaa376a74d8731325b529858f2"),
        (Prefix + "ai/scenarios/conditionalanims/mech_CA.meta", 589727, "3dcbc551c29b6f1fd032916d74da261af272a42619c98c436b43247c7b62e69b"),
        (Prefix + "ai/scenarios/conditionalanims/sequenceScenarios_CA.meta", 1798310, "13b8e39951e33c598ad1852c6c726295bc670c4f861c8babe4ea0b2b890f7be2"),
        (Prefix + "ai/scenarios/sequenceScenarios.meta", 107519, "fcc010546d5284d90ff6f556a53a2c4686f4807bdd23edc1f30e74daa8225824"),
        (Prefix + "iteminteractioninfo.meta", 554632, "c39a0fd38f957e98312c87f7705cfc5ac8615087600b7b439ed6ee11b1d19653")
    };

#if !COOP_LAUNCHER
    internal static string Hash(byte[] data)
    {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
    }

    public static string[] Install(string game, string archive)
    {
        if (!File.Exists(Path.Combine(game, "RDR2.exe")) || !File.Exists(Path.Combine(game, "vfs.asi")))
            throw new InvalidDataException("Choose the game folder and install LML first.");
        using (var mutex = new Mutex(false, "RDR2Coop.CharacterCompanions"))
        {
            try { if (!mutex.WaitOne(2000)) throw new IOException("Another companion installation is running."); }
            catch (AbandonedMutexException) { }
            try { return InstallVerified(game, archive, Files); }
            finally { mutex.ReleaseMutex(); }
        }
    }

    // Only the fixed manifest above supplies destination paths in production.
    internal static string[] InstallVerified(string game, string archive, (string path, int size, string hash)[] manifest)
    {
        var staged = new Dictionary<string, byte[]>();
        using (var stream = File.OpenRead(archive))
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
        {
            foreach (var file in manifest)
            {
                var entries = zip.Entries.Where(e =>
                {
                    string name = e.FullName.Replace('\\', '/');
                    return string.Equals(name, file.path, StringComparison.OrdinalIgnoreCase)
                        || name.EndsWith("/" + file.path, StringComparison.OrdinalIgnoreCase);
                }).Take(65).ToArray();
                if (entries.Length == 0 || entries.Length > 64)
                    throw new InvalidDataException("Missing or excessive copies of " + file.path);
                byte[] verified = null;
                foreach (var entry in entries)
                {
                    if (entry.Length != file.size) throw new InvalidDataException("Unexpected size: " + file.path);
                    using (var input = entry.Open())
                    using (var reader = new BinaryReader(input))
                    {
                        byte[] bytes = reader.ReadBytes(file.size);
                        if (bytes.Length != file.size || input.ReadByte() != -1 || Hash(bytes) != file.hash)
                            throw new InvalidDataException("Unverified companion data: " + file.path);
                        verified = bytes;
                    }
                }
                staged.Add(file.path, verified);
            }
        }

        // Preflight every destination. Existing identical resources are reused;
        // never replace another mod's file, even if the remaining seven match.
        var missing = new List<string>();
        foreach (var file in manifest)
        {
            string target = Target(game, file.path);
            if (File.Exists(target))
            {
                if (new FileInfo(target).Length != file.size || Hash(File.ReadAllBytes(target)) != file.hash)
                    throw new IOException("Conflicting LML resource: " + target + ". Back up and move it aside before testing.");
            }
            else missing.Add(file.path);
        }
        var installed = new List<string>();
        try
        {
            foreach (string path in missing)
            {
                string target = Target(game, path);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                string temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllBytes(temporary, staged[path]);
                    File.Move(temporary, target); // refuses a concurrent overwrite
                    installed.Add(path);
                }
                finally { if (File.Exists(temporary)) File.Delete(temporary); }
            }
            return installed.ToArray();
        }
        catch
        {
            foreach (string path in installed)
            {
                string target = Target(game, path);
                if (File.Exists(target) && Hash(File.ReadAllBytes(target)) == Hash(staged[path])) File.Delete(target);
            }
            throw;
        }
    }

    static string Target(string game, string relative)
    {
        string path = Path.GetFullPath(game);
        foreach (string part in relative.Split('/'))
        {
            if (part.Length == 0 || part == "." || part == ".." || part.Contains(":") || part.Contains("\\"))
                throw new InvalidDataException("Unsafe companion path.");
            path = Path.Combine(path, part);
            if ((Directory.Exists(path) || File.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Cannot install through a redirected LML path: " + path);
        }
        return path;
    }
#endif
}
