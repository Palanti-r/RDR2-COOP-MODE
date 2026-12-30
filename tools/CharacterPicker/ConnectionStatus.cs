using System;
using System.Drawing;
using System.Windows.Forms;
using RDR2Coop.Net;

// Persistent summary above both connection views. Never display raw peer
// messages, credentials, typed addresses or exception text in this strip.
sealed partial class ConnectionPage
{
    readonly Label gameLight = Lamp("GameLight"), voiceLight = Lamp("VoiceLight");
    readonly Label debugLine = new Label {
        Name = "ConnectionDebug", AutoEllipsis = true, Dock = DockStyle.Fill,
        Font = new Font("Consolas", 9f), Height = 22, TextAlign = ContentAlignment.MiddleLeft
    };
    string gameState = "Not tested", voiceState = "Not tested";
    string detail = "";
    bool onlineView;
    string peerState;

    static Label Lamp(string name) => new Label {
        Name = name, Dock = DockStyle.Fill, AutoEllipsis = true, Height = 28,
        Font = new Font("Segoe UI", 10f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft
    };

    Control StatusStrip()
    {
        var strip = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2,
            RowCount = 2, Margin = new Padding(12, 0, 12, 0) };
        strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        strip.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        strip.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        strip.Controls.Add(gameLight, 0, 0);
        strip.Controls.Add(voiceLight, 1, 0);
        strip.Controls.Add(debugLine, 0, 1);
        strip.SetColumnSpan(debugLine, 2);
        return strip;
    }

    static void PaintLamp(Label label, string title, string state)
    {
        label.Text = "● " + Words.Get(title) + " · " + Words.Get(state);
        switch (state)
        {
            case "Connected": case "Reachable": case "Room ready":
                label.ForeColor = FrontierTheme.Success; break;
            case "Failed": case "No response": case "Version mismatch":
                label.ForeColor = FrontierTheme.Error; break;
            case "Checking…": case "Connecting…": case "Room full":
                label.ForeColor = FrontierTheme.AccentText; break;
            default: label.ForeColor = FrontierTheme.Muted; break;
        }
    }

    public void RefreshStatus()
    {
        PaintLamp(gameLight, "Game", peerState ?? gameState);
        PaintLamp(voiceLight, "Voice", voiceState);
        debugLine.ForeColor = FrontierTheme.Muted;
        debugLine.Text = "DEBUG  " + (detail.Length == 0
            ? Words.Get(onlineView ? "Online Co-op" : "Direct IP") + " · " + Words.Get("Not tested")
            : detail);
    }

    void Report(string state, string info, bool voice = false)
    {
        if (voice) voiceState = state;
        else gameState = state;
        detail = DateTime.Now.ToString("HH:mm:ss") + " · " + info;
        RefreshStatus();
    }

    bool CanProbe()
    {
        if (!onlineView || PeerPassword != null) return true;
        ActionError.Show(this, "Connection", Words.Get("Create or join a room first."), hint: "Connect to a room before testing, or choose Direct IP.");
        return false;
    }

    void ResetChecks()
    {
        peerState = null;
        _revision++;
        gameState = voiceState = "Not tested";
        detail = "";
        RefreshStatus();
    }

    void ReportReply(RoomProbe.Reply reply, int port)
    {
        string state = reply.Version != WireProtocol.Version ? "Version mismatch" :
            reply.Players == reply.Max ? "Room full" : "Reachable";
        Report(state, $"UDP {port} · {reply.ElapsedMs} ms · v{reply.Version} · {reply.Players}/{reply.Max}");
    }

    public void PeerStatus(string state, string info, bool voice = false)
    {
        if (IsDisposed || Disposing || !onlineView) return;
        if (!voice) peerState = state;
        Report(state, info, voice);
    }
}
