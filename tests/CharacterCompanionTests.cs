using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

static class CharacterCompanionTests
{
    static void Check(bool ok, string why) { if (!ok) throw new Exception(why); }
    static void Reject(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException) { return; }
        throw new Exception("Invalid archive or conflicting destination accepted.");
    }

    public static void Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "coop-companions-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            byte[] a = Encoding.UTF8.GetBytes("fixture A"), b = Encoding.UTF8.GetBytes("fixture B");
            var manifest = new[] {
                (path: "lml/replace/first.meta", size: a.Length, hash: CharacterCompanionInstaller.Hash(a)),
                (path: "lml/replace/second.meta", size: b.Length, hash: CharacterCompanionInstaller.Hash(b))
            };
            string archive = Path.Combine(root, "fixture.zip");
            void Make(bool invalid)
            {
                if (File.Exists(archive)) File.Delete(archive);
                using (var stream = File.Create(archive))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    void Add(string name, byte[] bytes)
                    {
                        using (var entry = zip.CreateEntry(name).Open()) entry.Write(bytes, 0, bytes.Length);
                    }
                    Add("character A/" + manifest[0].path, a);
                    Add("character B/" + manifest[0].path, invalid ? b : a);
                    Add(manifest[1].path, b);
                    Add("../unrelated.meta", a);
                }
            }

            string game = Path.Combine(root, "game");
            Directory.CreateDirectory(game);
            string first = Path.Combine(game, manifest[0].path), second = Path.Combine(game, manifest[1].path);
            Make(true);
            Reject(() => CharacterCompanionInstaller.InstallVerified(game, archive, manifest));
            Check(!File.Exists(first) && !File.Exists(second), "invalid duplicate leaves game untouched");

            Make(false);
            Directory.CreateDirectory(Path.GetDirectoryName(second));
            File.WriteAllText(second, "different mod");
            Reject(() => CharacterCompanionInstaller.InstallVerified(game, archive, manifest));
            Check(!File.Exists(first) && File.ReadAllText(second) == "different mod", "conflict detected before writes");
            File.Delete(second);

            Directory.CreateDirectory(second);
            Reject(() => CharacterCompanionInstaller.InstallVerified(game, archive, manifest));
            Check(!File.Exists(first) && Directory.Exists(second), "failed second write rolls back first");
            Directory.Delete(second);

            var added = CharacterCompanionInstaller.InstallVerified(game, archive, manifest);
            Check(added.SequenceEqual(manifest.Select(f => f.path)), "reports newly installed files");
            Check(File.ReadAllBytes(first).SequenceEqual(a) && File.ReadAllBytes(second).SequenceEqual(b), "exact content installed");
            Check(CharacterCompanionInstaller.InstallVerified(game, archive, manifest).Length == 0, "identical resources reused");
            Check(!File.Exists(Path.Combine(root, "unrelated.meta")) && !File.Exists(Path.Combine(game, "unrelated.meta")), "unrelated archive paths ignored");
        }
        finally { Directory.Delete(root, true); }
    }
}
