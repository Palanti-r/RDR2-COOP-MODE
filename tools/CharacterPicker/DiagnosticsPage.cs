using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class DiagnosticsPage : FrontierPage
{
    readonly TextBox _folder = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, AccessibleName = "Game folder" };
    readonly Label _summary = new Label { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(3, 6, 3, 6) };
    readonly Button _refresh = new FrontierButton { Text = "Refresh", AutoSize = true, Enabled = false };
    readonly Button _copy = new FrontierButton { Text = "Copy report", AutoSize = true, Enabled = false };
    readonly Button _export = new FrontierButton { Text = "Save report", Enabled = false };
    readonly Button _open = new FrontierButton { Text = "Game folder", Enabled = false };
    readonly Button _copyNetwork = new FrontierButton { Text = "Copy network log", AutoSize = true, Enabled = false };
    readonly DataGridView _files = new DataGridView
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        AccessibleName = "Installation checks",
    };
    readonly TextBox _logs = LogViewer("Recent RDR2 logs");
    readonly TextBox _networkLog = LogViewer("Recent RDR2 Co-op network log");
    readonly FrontierButton[] _detailTabs = new FrontierButton[3];
    int _selectedDetail;

    static TextBox LogViewer(string caption) => new TextBox
    {
        Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, WordWrap = false,
        ScrollBars = ScrollBars.Both, AccessibleName = caption, Font = new Font("Consolas", 10.5f)
    };

    string _gameDirectory, _reportText;
    int _refreshId;

    public string GameDirectory => _gameDirectory;

    public DiagnosticsPage(Action<string> selectGameFolder) : base("Diagnostics")
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(8) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        for (int i = 0; i < 3; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var choose = new FrontierButton { Text = "Choose game folder…", AutoSize = true };
        choose.Click += (_, __) =>
        {
            using (var dialog = new FolderBrowserDialog { Description = "Choose the folder containing RDR2.exe.", ShowNewFolderButton = false })
            {
                if (_gameDirectory != null) dialog.SelectedPath = _gameDirectory;
                if (dialog.ShowDialog(this) == DialogResult.OK) selectGameFolder(dialog.SelectedPath);
            }
        };
        _refresh.Click += async (_, __) => await RefreshReport(true);
        _copy.Click += (_, __) => CopyText(_reportText, "Report copied.");
        _copyNetwork.Click += (_, __) => CopyText(_networkLog.Text, "Network log copied.");

        var toolbar = new ServerButtons(_refresh, _copy, _export, _open);
        _open.Click += (_, __) =>
        {
            try
            {
                if (!Directory.Exists(_gameDirectory)) throw new DirectoryNotFoundException("Choose the game folder first.");
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_gameDirectory) { UseShellExecute = true });
            }
            catch (Exception ex) { ActionError.Show(this, "Open folder", "Cannot open the game folder.", ex); _summary.Text = ex.Message; }
        };
        _export.Click += (_, __) =>
        {
            using (var dialog = new SaveFileDialog { Filter = "Text report|*.txt", FileName = "RDR2-Coop-diagnostics.txt" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try { File.WriteAllText(dialog.FileName, _reportText); _summary.Text = "Report saved. Review local paths and logs before sharing."; }
                catch (Exception ex) { _summary.Text = "Could not save report. " + ex.Message; ActionError.Show(this, "Save report", "Could not save report.", ex); }
            }
        };
        _files.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Result", FillWeight = 19, MinimumWidth = 70 });
        _files.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "File or check", FillWeight = 47 });
        _files.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Details", FillWeight = 44 });
        var details = CreateDetails();

        layout.Controls.Add(_folder, 0, 0);
        layout.Controls.Add(choose, 1, 0);
        layout.Controls.Add(toolbar, 0, 1);
        layout.SetColumnSpan(toolbar, 2);
        layout.Controls.Add(_summary, 0, 2);
        layout.SetColumnSpan(_summary, 2);
        layout.Controls.Add(details, 0, 3);
        layout.SetColumnSpan(details, 2);
        Controls.Add(layout);
        _summary.Text = "Choose the game folder to check essential installed files and read local logs.";
    }

    Control CreateDetails()
    {
        var layout = new TableLayoutPanel { Name = "DiagnosticTabs", Dock = DockStyle.Fill,
            ColumnCount = 4, RowCount = 2, Margin = Padding.Empty };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var logs = new FrontierPaper();
        logs.Controls.Add(_logs);
        var network = new FrontierPaper();
        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        tools.Controls.Add(_copyNetwork);
        network.Controls.Add(_networkLog);
        network.Controls.Add(tools);

        var body = new Panel { Dock = DockStyle.Fill, Margin = new Padding(3, 8, 3, 3) };
        Control[] views = { _files, logs, network };
        string[] titles = { "Installation", "Recent logs", "Network log" };
        string[] names = { "InstallationTab", "RecentLogsTab", "NetworkLogTab" };
        var hint = new FrontierHintButton("DetailHelp");
        string[] descriptions = {
            "Check the selected game folder for missing or outdated files.",
            "Read recent game and mod messages to see what happened before an error.",
            "Review connection attempts and timeouts. Check the log before sharing it."
        };
        void SelectDetail(int index)
        {
            _selectedDetail = index;
            hint.Explain(_detailTabs[index].Text, Words.Get(descriptions[index]));
            for (int i = 0; i < views.Length; i++)
            {
                _detailTabs[i].Active = i == index;
                _detailTabs[i].Invalidate();
                views[i].Visible = i == index;
            }
        }

        for (int i = 0; i < views.Length; i++)
        {
            int index = i;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / views.Length));
            var tab = new FrontierButton { Text = titles[i], Name = names[i], Dock = DockStyle.Fill, TabIndex = i };
            tab.Click += (_, __) => SelectDetail(index);
            _detailTabs[i] = tab;
            layout.Controls.Add(tab, i, 0);
            body.Controls.Add(views[i]);
        }
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.Controls.Add(hint, views.Length, 0);
        layout.Controls.Add(body, 0, 1);
        layout.SetColumnSpan(body, layout.ColumnCount);
        SelectDetail(0);
        return layout;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Tab) || keyData == (Keys.Control | Keys.Shift | Keys.Tab))
        {
            int step = (keyData & Keys.Shift) == 0 ? 1 : -1;
            var next = _detailTabs[(_selectedDetail + step + _detailTabs.Length) % _detailTabs.Length];
            next.Focus();
            next.PerformClick();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    public void SetTarget(string gameDirectory)
    {
        _refreshId++;
        _gameDirectory = gameDirectory;
        _open.Enabled = Directory.Exists(gameDirectory);
        _folder.Text = gameDirectory;
        _files.Rows.Clear();
        _logs.Clear();
        _networkLog.Clear();
        _reportText = null;
        _export.Enabled = _copy.Enabled = false;
        _copyNetwork.Enabled = false;
        _refresh.Enabled = true;
        _summary.Text = "Refresh essential installation checks and local logs.";
    }

    public async Task RefreshReport(bool manual = false)
    {
        string directory = _gameDirectory;
        if (directory == null) return;
        int request = ++_refreshId;
        _refresh.Enabled = false;
        _export.Enabled = _copy.Enabled = false;
        _copyNetwork.Enabled = false;
        _summary.Text = "Checking the installation and reading logs…";
        try
        {
            var result = await Task.Run(() => new
            {
                Report = InstallationDiagnostics.Check(directory),
                Logs = InstallationDiagnostics.ReadRecentLog(directory),
                NetworkLog = InstallationDiagnostics.ReadRecentNetworkLog(directory),
            });
            if (request != _refreshId || IsDisposed) return;
            ShowReport(result.Report, result.Logs, result.NetworkLog);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
        {
            if (request == _refreshId && !IsDisposed)
            {
                _summary.Text = "Could not check this installation. " + ex.Message;
                if (manual) ActionError.Show(this, "Diagnostics", "Could not check this installation.", ex);
            }
        }
        finally
        {
            if (request == _refreshId && !IsDisposed) _refresh.Enabled = true;
        }
    }

    void ShowReport(InstallationReport report, string logs, string networkLog)
    {
        _files.Rows.Clear();
        var reportText = new StringBuilder().AppendLine("RDR2 Co-op " + GetType().Assembly.GetName().Version + " · protocol " + RDR2Coop.Net.WireProtocol.Version).AppendLine("Game folder: " + report.GameDirectory).AppendLine("Loader: " + report.Loader);
        foreach (var finding in report.Findings.OrderByDescending(item => item.Severity))
        {
            int row = _files.Rows.Add(finding.Severity.ToString(), finding.Path, finding.Message);
            _files.Rows[row].Cells[1].ToolTipText = finding.Path;
            _files.Rows[row].Cells[2].ToolTipText = finding.Message;
            reportText.AppendLine($"{finding.Severity} | {finding.Path} | {finding.Message}");
        }
        int errors = report.Findings.Count(finding => finding.Severity == InstallationSeverity.Error);
        int warnings = report.Findings.Count(finding => finding.Severity == InstallationSeverity.Warning);
        _summary.Text = $"{report.Loader} loader · {errors} errors · {warnings} warnings";
        _logs.Text = logs;
        _networkLog.Text = networkLog ?? "No network log found. Start RDR2, load Story Mode, and click Refresh diagnostics again.";
        reportText.AppendLine().Append(logs);
        if (networkLog != null) reportText.AppendLine().AppendLine().Append(networkLog);
        _reportText = reportText.ToString();
        _export.Enabled = _copy.Enabled = true;
        _copyNetwork.Enabled = networkLog != null;
    }

    void CopyText(string text, string confirmation)
    {
        if (string.IsNullOrEmpty(text)) return;
        try
        {
            Clipboard.SetText(text);
            _summary.Text = confirmation;
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            _summary.Text = "Could not copy the text. " + ex.Message;
            ActionError.Show(this, "Copy details", "Could not copy the text.", ex);
        }
    }
}
