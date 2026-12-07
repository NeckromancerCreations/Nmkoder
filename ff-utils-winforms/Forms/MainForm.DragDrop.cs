using Nmkoder.UI;
using System.Drawing;
using System.Windows.Forms;

namespace Nmkoder.Forms
{
    /// <summary> Nmkoder 2: files can be dropped anywhere on the window, not only on the small drop area. </summary>
    partial class MainForm
    {
        Color inputPanelNormalColor;

        void InitDragDropAnywhere()
        {
            inputPanelNormalColor = inputPanel.BackColor;
            AllowDrop = true;
            HookDrop(this);
        }

        void HookDrop(Control parent)
        {
            if (parent != inputPanel) // inputPanel already has the original handlers from the designer
            {
                parent.DragEnter += AnywhereDragEnter;
                parent.DragDrop += AnywhereDragDrop;
                parent.DragLeave += AnywhereDragLeave;
            }
            else
            {
                parent.DragEnter += (s, e) => SetDropHighlight(true);
                parent.DragDrop += (s, e) => SetDropHighlight(false);
                parent.DragLeave += (s, e) => SetDropHighlight(false);
            }

            foreach (Control c in parent.Controls)
            {
                // Path boxes keep their own drop behaviour
                if (c == outputPath || c == av1anOutputPath)
                    continue;

                if (!c.AllowDrop && !(c is DataGridView))
                    c.AllowDrop = true;

                HookDrop(c);
            }
        }

        void AnywhereDragEnter(object sender, DragEventArgs e)
        {
            bool files = e.Data.GetDataPresent(DataFormats.FileDrop) && !Program.busy;
            e.Effect = files ? DragDropEffects.Copy : DragDropEffects.None;
            SetDropHighlight(files);
        }

        void AnywhereDragLeave(object sender, System.EventArgs e) => SetDropHighlight(false);

        void AnywhereDragDrop(object sender, DragEventArgs e)
        {
            SetDropHighlight(false);

            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                inputPanel_DragDrop(sender, e);
        }

        void SetDropHighlight(bool on)
        {
            inputPanel.BackColor = on ? Theme.AccentDim : inputPanelNormalColor;
        }
    }
}
