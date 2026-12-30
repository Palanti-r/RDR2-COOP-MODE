using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using RDR2Coop.Net;

sealed class RoomRegistriesPage : FrontierPage
{
    readonly ListBox _list = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true, AccessibleName = "Room registry URLs" };
    readonly TextBox _url = new TextBox { Dock = DockStyle.Fill, AccessibleName = "New room registry URL" };
    readonly Label _status = new Label { Dock = DockStyle.Fill, AutoEllipsis = true };
    readonly FrontierButton _delete = new FrontierButton { Text = "Delete selected", AutoSize = true, Height = 38 };
    readonly FrontierButton _primary = new FrontierButton { Text = "Make primary", AutoSize = true, Height = 38 };
    string _loaded;

    sealed class RegistryEntry
    {
        public readonly string Url;
        public RegistryEntry(string url) { Url = url; }
        public override string ToString() => Url == RoomRegistrySettings.DefaultUrl ? "Default registry" : Url;
    }

    public RoomRegistriesPage() : base("Room registries")
    {
        Padding = new Padding(12);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        var title = new Label { Text = "Room registry servers", Dock = DockStyle.Fill, Font = FrontierTheme.Heading };
        layout.Controls.Add(title, 0, 0); layout.SetColumnSpan(title, 2);
        var help = new Label { Text = "Search all URLs for rooms. The first is used to announce public hosted rooms. Delete all for LAN only. Save and restart RDR2.", Dock = DockStyle.Fill };
        layout.Controls.Add(help, 0, 1); layout.SetColumnSpan(help, 2);
        layout.Controls.Add(_url, 0, 2);
        var add = new FrontierButton { Text = "Add URL", AutoSize = true, Height = 36 };
        layout.Controls.Add(add, 1, 2);
        layout.Controls.Add(_list, 0, 3); layout.SetColumnSpan(_list, 2);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        var useDefault = new FrontierButton { Text = "Add default", AutoSize = true, Height = 38 };
        useDefault.Click += (_, __) => AddRegistry(RoomRegistrySettings.DefaultUrl);
        buttons.Controls.Add(_delete); buttons.Controls.Add(_primary); buttons.Controls.Add(useDefault);
        layout.Controls.Add(buttons, 0, 4); layout.SetColumnSpan(buttons, 2);
        layout.Controls.Add(_status, 0, 5); layout.SetColumnSpan(_status, 2);
        Controls.Add(layout);

        add.Click += (_, __) => AddUrl();
        _url.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AddUrl(); } };
        _delete.Click += (_, __) =>
        {
            int index = _list.SelectedIndex;
            if (index < 0) return;
            _list.Items.RemoveAt(index);
            if (_list.Items.Count > 0) _list.SelectedIndex = Math.Min(index, _list.Items.Count - 1);
            RefreshStatus();
        };
        _primary.Click += (_, __) =>
        {
            int index = _list.SelectedIndex;
            if (index <= 0) return;
            object item = _list.Items[index];
            _list.Items.RemoveAt(index); _list.Items.Insert(0, item);
            _list.SelectedIndex = 0;
            RefreshStatus();
        };
        _list.SelectedIndexChanged += (_, __) => RefreshButtons();
        RefreshStatus();
    }

    void InvalidRegistry(string reason)
    {
        _status.Text = reason;
        ActionError.Show(this, "Room registries", reason, hint: "Check the registry address and remove any duplicate entries.");
    }

    void AddUrl()
    {
        if (!RoomRegistrySettings.TryNormalize(_url.Text, out string url))
        { InvalidRegistry("Enter an HTTP or HTTPS registry URL without credentials or query parameters."); return; }
        AddRegistry(url);
    }

    void AddRegistry(string url)
    {
        if (_list.Items.Cast<RegistryEntry>().Any(entry => entry.Url == url)) { InvalidRegistry("This URL is already listed."); return; }
        if (_list.Items.Count >= RoomRegistrySettings.MaxRegistries) { InvalidRegistry("Maximum eight registries."); return; }
        _list.Items.Add(new RegistryEntry(url)); _list.SelectedIndex = _list.Items.Count - 1; _url.Clear();
        RefreshStatus();
    }

    void RefreshButtons()
    {
        _delete.Enabled = _list.SelectedIndex >= 0;
        _primary.Enabled = _list.SelectedIndex > 0;
    }

    void RefreshStatus()
    {
        RefreshButtons();
        _status.Text = _list.Items.Count == 0 ? "LAN only — no online registry."
            : "Primary: " + _list.Items[0] + "  (" + _list.Items.Count + " configured)";
    }

    public void LoadSettings(Ini ini)
    {
        string[] urls = RoomRegistrySettings.Read(ini.Get("Coop", "ListServer", ""), out string warning);
        _list.Items.Clear(); _list.Items.AddRange(urls.Select(url => new RegistryEntry(url)).ToArray()); _url.Clear();
        if (_list.Items.Count > 0) _list.SelectedIndex = 0;
        _loaded = RoomRegistrySettings.Write(urls);
        RefreshStatus();
        if (warning != null) _status.Text = warning + " " + _status.Text;
    }

    public void ExportChanges(IDictionary<string, IDictionary<string, string>> sections)
    {
        string value = RoomRegistrySettings.Write(_list.Items.Cast<RegistryEntry>().Select(entry => entry.Url));
        if (value == _loaded) return;
        sections["Coop"]["ListServer"] = value;
    }
}
