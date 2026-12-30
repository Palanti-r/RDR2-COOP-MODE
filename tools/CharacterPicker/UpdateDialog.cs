using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed partial class CharacterPicker
{
    // Use the same Windows host as uninstall so the installed launcher is no longer locked.
    const string UpdateWorker = @"
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
try {
    [void][Reflection.Assembly]::Load([IO.File]::ReadAllBytes($env:RDR2COOP_PICKER))
    $parent = Get-Process -Id ([int]$env:RDR2COOP_PARENT) -ErrorAction SilentlyContinue
    if ($parent -and !$parent.WaitForExit(30000)) { throw 'Close the launcher and try again.' }
    $message = [ReleaseUpdate]::Apply($env:RDR2COOP_GAME, $env:RDR2COOP_ZIP, $env:RDR2COOP_SHA, $env:RDR2COOP_VERSION)
} catch {
    $message = 'Update failed. ' + $_.Exception.GetBaseException().Message
} finally {
    [IO.File]::Delete($env:RDR2COOP_ZIP)
}
[void][Windows.Forms.MessageBox]::Show($message, 'RDR2 Co-op update')";

    bool updating;

    void AddUpdates(FlowLayoutPanel row)
    {
        var check = new FrontierButton { Text = "Check for updates", AutoSize = true };
        var master = new FrontierButton { Text = "Update from master", AutoSize = true };
        var notes = new LinkLabel { Text = "GitHub releases", AutoSize = true, Margin = new Padding(12, 10, 3, 3) };
        notes.LinkClicked += (_, __) =>
        {
            try { Process.Start(new ProcessStartInfo(ReleaseUpdate.Releases + "/latest") { UseShellExecute = true }); }
            catch (Exception ex) { ActionError.Show(this, "Open GitHub releases", "Could not open the releases page.", ex); }
        };
        check.Click += async (_, __) => await CheckRelease(check, false);
        master.Click += async (_, __) => await CheckRelease(master, true);
        row.Controls.Add(check);
        row.Controls.Add(master);
        row.Controls.Add(notes);
        FormClosing += (_, e) => { if (updating) e.Cancel = true; };
    }

    async Task CheckRelease(Button button, bool fromMaster)
    {
        if (updating || RequireStoppedServer()) return;
        string original = button.Text;
        string temp = Path.Combine(Path.GetTempPath(), "RDR2Coop-" + Guid.NewGuid().ToString("N") + ".zip");
        bool started = false;
        updating = true;
        Enabled = false;
        try
        {
            button.Text = "Checking GitHub…";
            var build = fromMaster ? await Task.Run(() => ReleaseUpdate.LatestMaster()) : null;
            Version latest = build?.Version ?? await Task.Run(() => ReleaseUpdate.Latest());
            var local = typeof(CharacterPicker).Assembly.GetName().Version;
            if (latest < new Version(local.Major, local.Minor, local.Build))
            {
                MessageBox.Show(this, "This launcher is newer than the selected build (v" + latest + ").");
                return;
            }
            string game = ChooseGameDirectory(_diagnostics.GameDirectory, "Choose the co-op installation to update");
            if (game == null) return;
            string launcher = Path.Combine(game, "RDR2-COOP.exe");
            Version installed = null;
            if (File.Exists(launcher))
            {
                var info = FileVersionInfo.GetVersionInfo(launcher);
                installed = new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart);
                if (installed > latest) throw new IOException("The installed launcher is newer than v" + latest + ".");
            }
            string prompt = build != null
                ? $"Install the tested GitHub master build v{latest} ({build.Commit.Substring(0, 12)})?\nThis development build may contain unreleased changes."
                : installed == latest ? "Already on v" + latest + ". Check and repair files?" :
                "Update to v" + latest + "?";
            prompt += "\n\n" + game +
                "\n\nClose RDR2 and save settings first. The launcher will download the full GitHub ZIP and close. " +
                "Only changed or missing standard co-op files will be installed. Existing settings, shared loaders and saves are kept.";
            if (MessageBox.Show(this, prompt, "RDR2 Co-op update", MessageBoxButtons.OKCancel,
                MessageBoxIcon.Information, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
            button.Text = "Downloading and verifying…";
            string sha = await Task.Run(() => build != null ? build.Fetch(temp) : ReleaseUpdate.Fetch(latest, temp));
            var start = UninstallDialog.WorkerStart(UpdateWorker, game);
            start.EnvironmentVariables["RDR2COOP_ZIP"] = temp;
            start.EnvironmentVariables["RDR2COOP_SHA"] = sha;
            start.EnvironmentVariables["RDR2COOP_VERSION"] = latest.ToString();
            using (Process.Start(start)) { }
            started = true;
        }
        catch (Exception ex) { ActionError.Show(this, "Update", "Could not update RDR2 Co-op.", ex); }
        finally
        {
            updating = false;
            Enabled = true;
            button.Text = original;
            if (!started)
                try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        if (started) Close();
    }
}
