using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

sealed class LmlInstallPanel : FlowLayoutPanel
{
    readonly Label _status = new Label { AutoSize = true, Margin = new Padding(3, 5, 3, 0) };
    readonly FlowLayoutPanel _sources = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
    readonly string _game;

    public bool Installed { get; private set; }
    public event EventHandler InstallationChanged;

    public LmlInstallPanel(string game)
    {
        _game = game;
        AutoSize = true;
        Dock = DockStyle.Fill;
        FlowDirection = FlowDirection.TopDown;
        WrapContents = false;
        Controls.Add(_status);
        if (LmlInstaller.HasBuiltInArchive)
        {
            UpdateStatus();
            return;
        }
        var zip = new Button { Text = "Install LML from ZIP…", AutoSize = true };
        var folder = new Button { Text = "Install LML from folder…", AutoSize = true };
        zip.Click += (_, __) =>
        {
            using (var dialog = new OpenFileDialog { Title = "Choose Lenny's Mod Loader Beta 11", Filter = "LML archive|*.zip" })
                if (dialog.ShowDialog(this) == DialogResult.OK) Install(dialog.FileName);
        };
        folder.Click += (_, __) =>
        {
            using (var dialog = new FolderBrowserDialog { Description = "Choose the unpacked LML Beta 11 or ModLoader folder.", ShowNewFolderButton = false })
                if (dialog.ShowDialog(this) == DialogResult.OK) Install(dialog.SelectedPath);
        };
        _sources.Controls.AddRange(new Control[] { zip, folder });
        var download = DownloadLink("Get Lenny's Mod Loader", "https://www.rdr2mods.com/downloads/rdr2/tools/76-lennys-mod-loader-rdr/");
        _sources.Controls.Add(download);
        Controls.Add(_sources);
        UpdateStatus();
    }

    LinkLabel DownloadLink(string label, string url)
    {
        var link = new LinkLabel { Text = label, AutoSize = true };
        link.LinkClicked += (_, __) =>
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Win32Exception) { MessageBox.Show(this, "Open this address in your browser:\n" + url, label); }
        };
        return link;
    }

    public bool Ready => Installed || LmlInstaller.HasBuiltInArchive;

    public void InstallBuiltInIfNeeded()
    {
        if (Installed) return;
        LmlInstaller.InstallBuiltIn(_game);
        UpdateStatus();
    }

    void Install(string source)
    {
        try
        {
            LmlInstaller.Install(_game, source);
            UpdateStatus();
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "Install Lenny's Mod Loader", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    void UpdateStatus()
    {
        Installed = LmlInstaller.IsInstalled(_game);
        if (Installed) _status.Text = "LML runtime files detected.";
        else if (LmlInstaller.HasBuiltInArchive) _status.Text = "Install will also install the built-in Lenny's Mod Loader Beta 11.";
        else _status.Text = "Close RDR2 and select your Lenny's Mod Loader Beta 11 download.";
        _sources.Visible = !Ready;
        InstallationChanged?.Invoke(this, EventArgs.Empty);
    }
}
