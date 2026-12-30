using System;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static class ActionError
{
    // Keep reports local. Never collect settings, command lines or helper stderr.
    static string Clean(string text)
    {
        text = Regex.Replace(text, @"(?i)\bR2-[a-z0-9_-]{22}|(?:https?|wss?)://[^\s]+", "[private]");
        return Regex.Replace(text, @"(?im)\b(password|passphrase|secret|token|authorization)\s*[:=]\s*[^\r\n]*", "$1=[private]");
    }

    // Exception.ToString can put an inner error on the same line as a secret.
    // Redact each message separately so the underlying cause remains visible.
    static string Details(string message, Exception error)
    {
        var report = new System.Text.StringBuilder(Clean(message));
        AppendException(report, error);
        return report.ToString();
    }

    static void AppendException(System.Text.StringBuilder report, Exception error)
    {
        if (error == null) return;
        report.AppendLine().AppendLine().Append(error.GetType().FullName)
            .Append(" (0x").Append(error.HResult.ToString("X8")).Append(") ").Append(Clean(error.Message));
        if (error is FileNotFoundException missing && missing.FileName != null)
            report.AppendLine().Append(Clean(missing.FileName));
        if (error.StackTrace != null) report.AppendLine().Append(Clean(error.StackTrace));
        if (error is AggregateException group)
        {
            foreach (var inner in group.InnerExceptions) AppendException(report, inner);
        }
        else AppendException(report, error.InnerException);
    }

    static string Advice(Exception error, string message)
    {
        var cause = error?.GetBaseException();
        if (cause is UnauthorizedAccessException)
            return "Check write permissions for the game folder and whether Windows Security blocked the file.";
        if (cause is FileNotFoundException || cause is DirectoryNotFoundException)
            return "Check the game folder in Diagnostics. Extract the complete player ZIP if files are missing.";
        if ((cause is SocketException socket && socket.SocketErrorCode == SocketError.AddressAlreadyInUse) ||
            (cause != null && cause.Message.IndexOf("is in use", StringComparison.OrdinalIgnoreCase) >= 0) ||
            message.IndexOf("is in use", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Stop the other server using this port. Close any duplicate launcher and try again.";
        if (cause is TimeoutException || cause is SocketException)
            return "Check the server address, port and firewall rules. Confirm that the server is running.";
        if (cause is ArgumentException) return "Check the settings and correct the value described below.";
        if (cause is IOException)
            return "Check the file path, free space and permissions. Close any program locking the file.";
        return "Review the details below. If the problem persists, open Diagnostics and check the recent logs.";
    }

    public static void Show(Control owner, string action, string message, Exception error = null, string hint = null)
    {
        if (owner == null || owner.IsDisposed || owner.Disposing) return;
        using (var window = Create(action, message, error, hint))
            window.ShowDialog(owner.FindForm() ?? owner);
    }

    internal static Form Create(string action, string message, Exception error, string hint)
    {
        var window = new Form { Text = "RDR2 Co-op — " + Words.Get(action), StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(640, 410), MinimumSize = new Size(460, 340), MinimizeBox = false, ShowInTaskbar = false };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(14) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var heading = new Label { AutoSize = true, Dock = DockStyle.Fill, UseMnemonic = false,
            Font = FrontierTheme.Heading, Text = Words.Get("Action failed") + " — " + Words.Get(action) };
        var advice = new Label { AutoSize = true, Dock = DockStyle.Fill, UseMnemonic = false,
            Padding = new Padding(0, 6, 0, 10), Text = Words.Get("What to try") + " — " + (hint ?? Advice(error, message)) };
        var details = new TextBox { Name = "ErrorDetails", Dock = DockStyle.Fill, ReadOnly = true, Multiline = true,
            ScrollBars = ScrollBars.Vertical, WordWrap = true, AccessibleName = Words.Get("Error details"),
            Text = Details(message, error) };
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var close = new FrontierButton { Text = Words.Get("Close"), AutoSize = true, DialogResult = DialogResult.Cancel };
        var copy = new FrontierButton { Name = "CopyError", Text = Words.Get("Copy details"), AutoSize = true, Accent = true };
        copy.Click += (_, __) =>
        {
            try
            {
                Clipboard.SetText(heading.Text + Environment.NewLine + details.Text + Environment.NewLine + advice.Text);
                copy.Text = Words.Get("Copied");
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                copy.Text = Words.Get("Copy failed");
                details.Focus();
                details.SelectAll();
            }
        };
        buttons.Controls.AddRange(new Control[] { close, copy });
        layout.Controls.AddRange(new Control[] { heading, advice, details, buttons });
        window.Controls.Add(layout);
        window.CancelButton = close;
        window.ActiveControl = close;
        FrontierTheme.Apply(window);
        return window;
    }
}
