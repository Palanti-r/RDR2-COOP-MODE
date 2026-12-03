using System;
using System.IO;
using System.IO.Compression;
using System.Linq;

static partial class NetTests
{
    static void CheckIncompleteLml()
    {
        WithProfileGame(game =>
        {
            string zip = Path.Combine(game, "lml_rdr_beta_11.zip");
            using (var file = File.Create(zip))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
                archive.CreateEntry("ModLoader/lml.ini");
            Check(!LmlInstaller.IsInstalled(game), "a partial installation is detectable");
            ExpectProfileError(() => LmlInstaller.Install(game, zip), "Unexpected lml.ini");
            string folder = Path.Combine(game, "ModLoader");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "lml.ini"), "incomplete download");
            ExpectProfileError(() => LmlInstaller.Install(game, folder), "Unexpected lml.ini");
            Check(!File.Exists(Path.Combine(game, "lml.ini")) && !Directory.EnumerateDirectories(game, ".coop-lml-*").Any(),
                "invalid sources left no installed or staged files");
        });
    }

    static void CheckOfficialLml(string zip)
    {
        WithProfileGame(game =>
        {
            File.Delete(Path.Combine(game, "vfs.asi"));
            string mods = Path.Combine(game, "lml");
            Directory.CreateDirectory(mods);
            File.WriteAllText(Path.Combine(mods, "mods.xml"), "my load order");
            string config = Path.Combine(game, "lml.ini");
            File.WriteAllText(config, "custom settings");
            LmlInstaller.Install(game, zip);
            Check(LmlInstaller.IsInstalled(game) && File.ReadAllText(config) == "custom settings", "ZIP install preserved settings");
            Check(File.ReadAllText(Path.Combine(mods, "mods.xml")) == "my load order" && !Directory.Exists(Path.Combine(game, "ModManager")),
                "existing mods preserved and example mods and manager omitted");

            string source = Path.Combine(game, "unpacked");
            string folder = Path.Combine(source, "ModLoader");
            Directory.CreateDirectory(folder);
            using (var file = File.OpenRead(zip))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Read))
                foreach (var entry in archive.Entries.Where(e => e.FullName.StartsWith("ModLoader/") && e.Length != 0))
                    using (var input = entry.Open())
                    using (var output = File.Create(Path.Combine(folder, entry.Name))) input.CopyTo(output);

            string core = Path.Combine(game, "ModManager.Core.dll");
            string asi = Path.Combine(game, "vfs.asi");
            File.Delete(asi);
            File.WriteAllText(core, "different existing DLL");
            try { LmlInstaller.Install(game, folder); throw new Exception("accepted a conflicting existing DLL"); }
            catch (IOException ex) { Check(ex.Message.Contains("ModManager.Core.dll"), "named the existing conflict"); }
            Check(!File.Exists(asi) && File.ReadAllText(core) == "different existing DLL", "conflict preserved the partial installation");
            File.Delete(core);
            Directory.CreateDirectory(asi);
            try { LmlInstaller.Install(game, folder); throw new Exception("expected a commit failure"); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            Check(!File.Exists(core), "rolled back a partial copy after a commit failure");
            Directory.Delete(asi);
            LmlInstaller.Install(game, source);
            File.Delete(asi);
            LmlInstaller.Install(game, folder);
            LmlInstaller.Install(game, zip);
            Check(LmlInstaller.IsInstalled(game) && File.ReadAllText(config) == "custom settings", "both folder forms and reinstall succeeded");
        });
    }
}
