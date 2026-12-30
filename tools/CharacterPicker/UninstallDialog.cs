using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

static class UninstallDialog
{
    // All user-controlled values travel in the environment, never in PowerShell source.
    const string Worker = @"
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
try {
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($env:RDR2COOP_PICKER))
    $parent = Get-Process -Id ([int]$env:RDR2COOP_PARENT) -ErrorAction SilentlyContinue
    if ($parent -and !$parent.WaitForExit(30000)) { throw 'Close the picker and try again.' }
    $message = [RDR2CoopUninstall]::Remove($env:RDR2COOP_GAME, $env:RDR2COOP_SHARED -eq '1')
    [void][Windows.Forms.MessageBox]::Show($message, 'RDR2 Co-op uninstall')
} catch {
    $message = $_.Exception.GetBaseException().Message
    [void][Windows.Forms.MessageBox]::Show($message + [Environment]::NewLine + 'Reopen the picker to retry.', 'Uninstall incomplete')
    exit 1
}";

    public static bool ConfirmAndStart(Form owner, string game)
    {
        using (var dialog = new Form { Text = "Uninstall RDR2 Co-op", StartPosition = FormStartPosition.CenterParent,
            Font = owner.Font, AutoScaleMode = AutoScaleMode.Dpi, FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink })
        using (var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(16), Dock = DockStyle.Fill })
        {
            layout.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(540, 0), Text =
                "Remove the co-op mod, its settings, character profiles and installed launcher from this game folder?" });
            layout.Controls.Add(new TextBox { ReadOnly = true, Text = game, Width = 540, AccessibleName = "Game folder" });
            layout.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(540, 0), Margin = new Padding(3, 10, 3, 6),
                Text = "Your story saves and save backups will be kept. Close RDR2 before continuing." });
            var shared = new CheckBox { AutoSize = true, MaximumSize = new Size(540, 0),
                Text = "Also remove matching ScriptHook, ASI loader, LML and character companion files. Other mods may need these." };
            layout.Controls.Add(shared);
            var buttons = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(0, 12, 0, 0) };
            var cancel = new Button { AutoSize = true, Text = "Cancel", DialogResult = DialogResult.Cancel };
            var uninstall = new Button { AutoSize = true, Text = "Uninstall", DialogResult = DialogResult.OK };
            buttons.Controls.AddRange(new Control[] { cancel, uninstall });
            layout.Controls.Add(buttons);
            dialog.Controls.Add(layout);
            dialog.CancelButton = dialog.AcceptButton = cancel;
            dialog.ActiveControl = cancel;
            if (dialog.ShowDialog(owner) != DialogResult.OK) return false;

            var start = WorkerStart(Worker, game);
            start.EnvironmentVariables["RDR2COOP_SHARED"] = shared.Checked ? "1" : "0";
            try
            {
                using (Process.Start(start)) { }
                return true;
            }
            catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException || ex is IOException)
            {
                ActionError.Show(owner, "Uninstall", "Could not start uninstall.", ex);
                return false;
            }
        }
    }

    internal static ProcessStartInfo WorkerStart(string script, string game)
    {
        var start = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            Arguments = "-NoLogo -NoProfile -NonInteractive -STA -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(script)),
            WorkingDirectory = Environment.SystemDirectory,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        start.EnvironmentVariables["RDR2COOP_PICKER"] = Application.ExecutablePath;
        start.EnvironmentVariables["RDR2COOP_GAME"] = game;
        using (var current = Process.GetCurrentProcess())
            start.EnvironmentVariables["RDR2COOP_PARENT"] = current.Id.ToString(CultureInfo.InvariantCulture);
        return start;
    }
}
