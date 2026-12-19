using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

static class Words
{
    static readonly string[] Codes = { "en","ru","es","pt","fr","de","it","pl","zh","ja" };
    static readonly string[] Names = { "English","Русский","Español","Português","Français","Deutsch","Italiano","Polski","简体中文","日本語" };
    const string Key = @"HKEY_CURRENT_USER\Software\RDR2Coop";
    static readonly Dictionary<string,string[]> Lines = new Dictionary<string,string[]>();
    static int index;

    static Words()
    {
        using (var input = new StreamReader(typeof(Words).Assembly.GetManifestResourceStream("LauncherLanguages")))
        {
            string line;
            while ((line = input.ReadLine()) != null)
            {
                var values = line.Split('|');
                if (values.Length == Codes.Length) Lines.Add(values[0],values);
            }
        }
        string code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        try { code = Registry.GetValue(Key, "Language", code) as string ?? code; } catch (Exception) { }
        index = Math.Max(0, Array.IndexOf(Codes,code));
    }

    public static string Get(string text) => text != null && Lines.TryGetValue(text,out var row) ? row[index] : text;

    // Translate only static captions. Never interpret game settings, log lines
    // or player-entered text as language keys.
    public static void Install(Form window, Control banner, Action refresh)
    {
        var captions = new Dictionary<Control,string>();
        bool applying = false;
        void Collect(Control parent)
        {
            foreach (Control item in parent.Controls)
            {
                if ((item is ButtonBase || item is Label || item is GroupBox || item is TabPage)
                    && Lines.ContainsKey(item.Text)) captions[item]=item.Text;
                if (item is ButtonBase)
                    item.TextChanged += (_,__) => {
                        if (applying) return;
                        string key = item.Text;
                        if (!Lines.ContainsKey(key)) { captions.Remove(item); return; }
                        captions[item] = key;
                        applying = true;
                        try { item.Text = Get(key); }
                        finally { applying = false; }
                    };
                Collect(item);
            }
        }
        Collect(window);
        var menu = new ContextMenuStrip();
        var pick = new Button { Width=104,Height=40,Anchor=AnchorStyles.Right|AnchorStyles.Top,
            Left=banner.Width-122,Top=15,FlatStyle=FlatStyle.Flat,BackColor=FrontierTheme.Ink,
            ForeColor=FrontierTheme.Cream,TextImageRelation=TextImageRelation.ImageBeforeText,
            Image=Globe(),AccessibleName="Language",Name="LanguagePicker",ContextMenuStrip=menu };
        pick.FlatAppearance.BorderColor=FrontierTheme.Gold;
        banner.Controls.Add(pick);
        banner.Resize += (_,__) => pick.Left = Math.Max(0, banner.ClientSize.Width - pick.Width - 16);
        void Apply()
        {
            applying = true;
            window.SuspendLayout();
            try
            {
                foreach (var entry in captions)
                {
                    entry.Key.Text=Get(entry.Value);
                    if (entry.Key is ButtonBase) entry.Key.AccessibleName=entry.Key.Text;
                }
                pick.Text=" " + Codes[index].ToUpperInvariant() + " ▾";
                for (int i=0;i<menu.Items.Count;i++) ((ToolStripMenuItem)menu.Items[i]).Checked=i==index;
                refresh();
            }
            finally { applying = false; window.ResumeLayout(true); }
        }
        for (int i=0;i<Names.Length;i++)
        {
            int lang=i;
            menu.Items.Add(new ToolStripMenuItem(Names[i],null,(_,__)=>{
                index=lang;
                try { Registry.SetValue(Key,"Language",Codes[index]); } catch(Exception) { }
                Apply();
            }));
        }
        pick.Click+=(_,__)=>menu.Show(pick,0,pick.Height);
        pick.Disposed+=(_,__)=>{ menu.Dispose(); pick.Image.Dispose(); };
        Apply();
    }

    static Bitmap Globe()
    {
        var icon=new Bitmap(24,24);
        using (var g=Graphics.FromImage(icon))
        using (var pen=new Pen(FrontierTheme.Cream,1.6f))
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.DrawEllipse(pen,2,2,20,20);
            g.DrawEllipse(pen,7,2,10,20);
            g.DrawLine(pen,2,12,22,12);
            g.DrawLine(pen,4,7,20,7);
            g.DrawLine(pen,4,17,20,17);
        }
        return icon;
    }
}
