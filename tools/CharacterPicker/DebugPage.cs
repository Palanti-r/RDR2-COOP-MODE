using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using RDR2Coop.Net;

sealed class DebugPage : FrontierPage
{
    readonly Label _message = new Label { AutoSize = true, MaximumSize = new Size(580, 0) };
    readonly Label _live = new Label { AutoSize = true, MaximumSize = new Size(580, 0), Font = new Font(FontFamily.GenericMonospace, 9f) };
    readonly Timer _timer = new Timer { Interval = 1000 };
    string _ini;

    public DebugPage() : base("God Mode / Debug")
    {
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(12) };
        var layout = ConnectionPage.CreateLayout();
        ConnectionPage.AddNote(layout, "Story Mode development only. God mode and healing require an external loopback relay with no ordinary remote players. They are blocked during missions and unsafe states.");
        ConnectionPage.AddNote(layout, "To change your character, use F10 > Character inside the game.");
        ConnectionPage.AddRow(layout, "God mode", Button("Enable for 10 minutes", () =>
        {
            var request = LiveDebugConfig.Read(_ini);
            request.GodUntil = LiveDebugConfig.Now + 600000;
            LiveDebugConfig.Save(_ini, request);
            _message.Text = "God mode requested. Check live status below.";
        }));
        ConnectionPage.AddRow(layout, "", Button("Disable all debug actions", () =>
        {
            LiveDebugConfig.Save(_ini, default);
            _message.Text = "Debug actions disabled.";
        }));
        ConnectionPage.AddRow(layout, "Health", Button("Heal local player", () =>
        {
            var request = LiveDebugConfig.Read(_ini);
            request.HealAt = LiveDebugConfig.Now;
            LiveDebugConfig.Save(_ini, request);
            _message.Text = "Heal requested (expires after 15 seconds).";
        }));
        ConnectionPage.AddRow(layout, "Diagnostics", Button("Save network log beside RDR2.exe", ExportLog));
        ConnectionPage.AddWide(layout, _message);
        ConnectionPage.AddNote(layout, "Live game status (updates about once per second)");
        ConnectionPage.AddWide(layout, _live);
        scroll.Controls.Add(layout);
        Controls.Add(scroll);
        _timer.Tick += (_, __) => { if (Visible) RefreshLive(); };
        _timer.Start();
    }

    Button Button(string label, Action act)
    {
        var button = new Button { Text = label, AutoSize = true };
        button.Click += (_, __) =>
        {
            if (_ini == null) return;
            try { act(); RefreshLive(); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            { _message.Text = "Debug action failed: " + ex.Message; }
        };
        return button;
    }

    public void SetTarget(string ini)
    {
        _ini = ini;
        _message.Text = "";
        RefreshLive();
    }

    void RefreshLive()
    {
        try { _live.Text = _ini == null ? "Choose an installed game first." : LiveDebugConfig.ReadStatus(_ini); }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { _live.Text = "Status unavailable: " + ex.Message; }
    }

    void ExportLog()
    {
        string folder = InstallationDiagnostics.GameDirectoryForIni(_ini);
        string source = Path.Combine(folder, "scripts", "RDR2Coop.Network.log");
        string target = Path.Combine(folder, "RDR2Coop.Debug." + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".log");
        using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write))
            input.CopyTo(output);
        _message.Text = "Saved: " + Path.GetFileName(target);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
