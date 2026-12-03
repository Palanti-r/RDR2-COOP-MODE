using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Character = CharacterPicker.Character;

sealed class CharacterGallery : UserControl
{
    readonly ComboBox _models;
    readonly Button _apply;
    readonly Label _help;
    readonly TextBox _search = new TextBox { Width = 230, AccessibleName = "Search characters" };
    readonly FlowLayoutPanel _cards = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true, Padding = new Padding(6) };
    readonly Label _selected = new Label { AutoSize = true };
    readonly Label _status = new Label { AutoSize = true, MaximumSize = new Size(600, 0) };
    readonly Button _fetch = new Button { AutoSize = true, Text = "Fetch wiki portrait" };
    readonly Button _import = new Button { AutoSize = true, Text = "Import portrait..." };
    readonly LinkLabel _wiki = new LinkLabel { AutoSize = true, Text = "Open character on Red Dead Wiki" };
    readonly List<Button> _tiles = new List<Button>();
    bool _guest = true, _busy;
    Character Selected => _models.SelectedItem as Character;

    public CharacterGallery(ComboBox models, Button apply, Label help)
    {
        _models = models; _apply = apply; _help = help;
        Dock = DockStyle.Fill;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(6) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var title = new Label { Text = "SELECT YOUR CHARACTER", AutoSize = true, Font = FrontierTheme.Heading, Margin = new Padding(4, 8, 4, 8) };
        layout.Controls.Add(title, 0, 0);
        var search = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
        search.Controls.Add(new Label { Text = "Search", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
        search.Controls.Add(_search);
        search.Controls.Add(_models);
        layout.Controls.Add(search, 0, 1);
        layout.Controls.Add(_cards, 0, 2);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        actions.Controls.AddRange(new Control[] { _apply, _fetch, _import, _wiki });
        layout.Controls.Add(actions, 0, 3);
        var details = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        details.Controls.AddRange(new Control[] { _selected, _help, _status });
        layout.Controls.Add(details, 0, 4);
        Controls.Add(layout);
        _search.TextChanged += (_, __) => RefreshCatalog();
        _models.SelectedIndexChanged += (_, __) => UpdateSelection();
        _fetch.Click += async (_, __) => await FetchSelected();
        _import.Click += (_, __) => ImportSelected();
        _wiki.LinkClicked += (_, __) =>
        {
            string url = WikiPortraits.Page(Selected?.Model);
            if (url == null) return;
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { _status.Text = "Could not open wiki: " + ex.Message; }
        };
        _selected.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
        _status.Text = "Six default portraits are included. Fetch or import a replacement for any model; images work offline.";
        RefreshCatalog();
    }

    public void SetGuestMode(bool guest)
    {
        _guest = guest;
        _cards.Enabled = guest;
        _search.Enabled = guest;
        UpdateSelection();
    }

    public void RefreshCatalog()
    {
        _cards.SuspendLayout();
        try
        {
            foreach (var tile in _tiles) { _cards.Controls.Remove(tile); tile.Image?.Dispose(); tile.Dispose(); }
            _tiles.Clear();
            string search = _search.Text.Trim();
            foreach (Character character in _models.Items.Cast<Character>().OrderBy(c => PortraitOrder(c.Model)))
            {
                if (character.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                    character.Model.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var tile = new FrontierPortrait {
                    Tag = character, Text = character.Name, AccessibleName = character.Name,
                    Width = 178, Height = 232, Margin = new Padding(7), FlatStyle = FlatStyle.Flat,
                    TextImageRelation = TextImageRelation.ImageAboveText,
                    ImageAlign = ContentAlignment.MiddleCenter, TextAlign = ContentAlignment.MiddleCenter,
                    Image = WikiPortraits.Load(character.Model) ?? Placeholder(character.Name),
                    UseVisualStyleBackColor = false, Padding = new Padding(4)
                };
                tile.Click += (_, __) => { if (_guest) _models.SelectedItem = character; };
                _tiles.Add(tile);
                _cards.Controls.Add(tile);
                FrontierTheme.Apply(tile, true);
            }
            UpdateSelection();
        }
        finally { _cards.ResumeLayout(true); }
    }

    static int PortraitOrder(string model)
    {
        string[] main = { "PLAYER_ZERO", "PLAYER_THREE", "CS_DUTCH", "CS_MRSADLER", "CS_CHARLESSMITH", "CS_MICAHBELL" };
        int index = Array.FindIndex(main, s => string.Equals(s, model, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? main.Length : index;
    }

    static Bitmap Placeholder(string name)
    {
        var image = new Bitmap(WikiPortraits.Width, WikiPortraits.Height);
        using (var g = Graphics.FromImage(image))
        using (var font = new Font(SystemFonts.MessageBoxFont.FontFamily, 20f, FontStyle.Bold))
        {
            g.Clear(FrontierTheme.Leather);
            string initials = string.Concat(name.Split(' ').Where(s => s.Length > 0).Take(2).Select(s => char.ToUpperInvariant(s[0])));
            TextRenderer.DrawText(g, initials, font, new Rectangle(0, 0, image.Width, image.Height), FrontierTheme.Paper, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            using (var pen = new Pen(FrontierTheme.Gold)) g.DrawRectangle(pen, 3, 3, image.Width - 7, image.Height - 7);
        }
        return image;
    }

    void UpdateSelection()
    {
        Character current = Selected;
        _selected.Text = current == null ? "No selection" : current.Name + "  |  " + (current.Model.Length == 0 ? "Restore story save" : current.Model);
        foreach (var tile in _tiles)
        {
            bool active = ReferenceEquals(tile.Tag, current);
            ((FrontierPortrait)tile).Active = active;
            tile.Invalidate();
        }
        bool mapped = WikiPortraits.Page(current?.Model) != null;
        _fetch.Enabled = _guest && !_busy && mapped;
        _import.Enabled = _guest && !_busy && current != null && current.Model.Length > 0;
        _wiki.Enabled = mapped;
    }

    async Task FetchSelected()
    {
        Character character = Selected;
        if (character == null || WikiPortraits.Page(character.Model) == null || _busy) return;
        _busy = true; UpdateSelection();
        _status.Text = "Requesting " + character.Name + " from Red Dead Wiki...";
        try
        {
            await Task.Run(() => WikiPortraits.Fetch(character.Model));
            if (IsDisposed) return;
            RefreshCatalog();
            _status.Text = "Wiki article image cached for " + character.Name + ". Import another image if this preview is not the desired portrait.";
        }
        catch (Exception ex) when (ex is IOException || ex is System.Net.WebException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is System.Runtime.InteropServices.ExternalException || ex is OutOfMemoryException)
        {
            if (!IsDisposed) _status.Text = "Wiki portrait unavailable: " + ex.Message + ". Use Import portrait.";
        }
        finally { _busy = false; if (!IsDisposed) UpdateSelection(); }
    }

    void ImportSelected()
    {
        Character character = Selected;
        if (character == null || character.Model.Length == 0) return;
        using (var dialog = new OpenFileDialog { Filter = "Portrait images|*.png;*.jpg;*.jpeg;*.bmp|All files|*.*", CheckFileExists = true })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try { WikiPortraits.Import(character.Model, dialog.FileName); RefreshCatalog(); _status.Text = "Local portrait saved for " + character.Name; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is System.Runtime.InteropServices.ExternalException || ex is OutOfMemoryException)
            { _status.Text = "Portrait import failed: " + ex.Message; }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) foreach (var tile in _tiles) { tile.Image?.Dispose(); tile.Image = null; }
        base.Dispose(disposing);
    }
}
