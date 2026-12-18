using System;
using System.Drawing;
using System.Windows.Forms;

// A table row gets its width from the connection page. Measure the painted
// captions instead of feeding the previous button widths back into AutoSize.
sealed class ServerButtons : Panel
{
    public ServerButtons(params Button[] buttons)
    {
        Dock = DockStyle.Fill;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Controls.AddRange(buttons);
    }

    protected override void OnControlAdded(ControlEventArgs e)
    {
        e.Control.AutoSize = false;
        e.Control.TextChanged += CaptionChanged;
        base.OnControlAdded(e);
    }

    void CaptionChanged(object sender, EventArgs args)
    {
        Parent?.PerformLayout();
        PerformLayout();
    }

    public override Size GetPreferredSize(Size proposedSize) => Arrange(proposedSize.Width, false);

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        Arrange(ClientSize.Width, true);
    }

    Size Arrange(int width, bool place)
    {
        if (Controls.Count == 0) return Size.Empty;
        int cell = 1, height = 1;
        foreach (Control button in Controls)
        {
            var text = TextRenderer.MeasureText(button.Text, button.Font);
            cell = Math.Max(cell, text.Width + 36);
            height = Math.Max(height, text.Height + 20);
        }
        int columns = width <= 0 ? Controls.Count : Math.Max(1, Math.Min(Controls.Count, width / cell));
        if (place)
        {
            for (int i = 0; i < Controls.Count; i++)
            {
                int col = i % columns;
                int count = Math.Min(columns, Controls.Count - i + col);
                int left = width * col / count, right = width * (col + 1) / count;
                Controls[i].SetBounds(left + 3, i / columns * height + 3, Math.Max(1, right - left - 6), height - 6);
            }
        }
        return new Size(cell, height * ((Controls.Count + columns - 1) / columns));
    }
}
