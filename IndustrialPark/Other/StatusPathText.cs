using System;
using System.Windows.Forms;

namespace IndustrialPark;

internal static class StatusPathText
{
    internal static void Set(ToolStripStatusLabel label, string prefix, string path, string emptyText = "None")
    {
        string value = string.IsNullOrEmpty(path) ? emptyText : path;
        label.ToolTipText = prefix + value;
        int width = Math.Max(0, label.Width - label.Padding.Horizontal - 4);
        bool Fits(string text) => TextRenderer.MeasureText(text, label.Font).Width <= width;
        string text = prefix + value;
        if (!Fits(text))
        {
            int low = 0;
            int high = value.Length;
            while (low < high)
            {
                int count = low + (high - low + 1) / 2;
                string candidate = string.Concat(prefix, value.AsSpan(0, (count + 1) / 2), "...", value.AsSpan(value.Length - count / 2));
                if (Fits(candidate))
                    low = count;
                else
                    high = count - 1;
            }
            text = string.Concat(prefix, value.AsSpan(0, (low + 1) / 2), "...", value.AsSpan(value.Length - low / 2));
        }
        if (label.Text != text)
            label.Text = text;
    }
}
