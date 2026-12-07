using Nmkoder.Data;
using Nmkoder.IO;
using Nmkoder.UI;
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Nmkoder.Forms
{
    /// <summary> Nmkoder 2: resizable layout, theme and window state. </summary>
    partial class MainForm
    {
        const AnchorStyles TL = AnchorStyles.Top | AnchorStyles.Left;
        const AnchorStyles TR = AnchorStyles.Top | AnchorStyles.Right;
        const AnchorStyles BL = AnchorStyles.Bottom | AnchorStyles.Left;
        const AnchorStyles BR = AnchorStyles.Bottom | AnchorStyles.Right;
        const AnchorStyles TLR = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        const AnchorStyles BLR = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        const AnchorStyles TBL = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
        const AnchorStyles ALL = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

        Label versionLabel;

        void InitModernUi()
        {
            Theme.NormalizeScaling(this); // DPI + Segoe UI scaling first: everything below captures sizes
            SuspendLayout();

            // Window: resizable and maximizable; the designed size becomes the minimum
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimumSize = Size;
            StartPosition = FormStartPosition.CenterScreen;

            // Nested pages first (heuristic), then explicit anchors for the main areas override it
            foreach (Control page in new Control[] { fileListPage, streamListPage, quickConvertPage, av1anPage })
            {
                AutoAnchor(page);
            }

            // Header
            titleLabel.Font = new Font(Theme.UiFont, 20f, FontStyle.Bold);
            titleLabel.ForeColor = Theme.Text;
            versionLabel = new Label
            {
                AutoSize = true,
                Text = $"v{Application.ProductVersion.Split('.').Take(2).Aggregate((a, b) => a + "." + b)}  ·  FFmpeg toolkit",
                ForeColor = Theme.TextDim,
                BackColor = Color.Transparent,
                Font = new Font(Theme.UiFont, 9f),
                Anchor = TL,
            };
            Controls.Add(versionLabel);
            versionLabel.Location = new Point(titleLabel.Right + 8, titleLabel.Bottom - versionLabel.PreferredHeight - 6);
            progressCircle.Left = versionLabel.Location.X + versionLabel.PreferredWidth + 14;

            foreach (Control c in new Control[] { discordBtn, patreonBtn, paypalBtn })
                c.Anchor = TR;

            // Left column
            inputPanel.Anchor = TBL;
            inputDropPanel.Anchor = TLR;
            thumbnail.Anchor = ALL;
            thumbInfo.Anchor = BL;
            taskMode.Anchor = BL;
            panel6.Anchor = BL;
            runBtn.Anchor = BL;
            busyControlsPanel.Anchor = BL;
            currentActionLabel.Anchor = BL;

            // Right side
            tabList.Anchor = ALL;
            logTbox.Anchor = BLR;
            progBar.Anchor = BLR;

            // File list
            Pin(fileList, ALL);
            Pin(fileListMode, TLR);
            foreach (Control c in new Control[] { fileListMoveUpBtn, fileListMoveDownBtn, fileListRemoveBtn, addTracksFromFileBtn, fileListSortBtn })
                Pin(c, TR);

            // Track list
            Pin(streamListView, ALL);
            Pin(streamListBlockPanel, ALL);
            Pin(streamDetails, BLR);
            foreach (Control c in new Control[] { trackListExtractTracksBtn, trackListSortTracksBtn, trackListCheckTracksBtn, trackListMoveUpBtn, trackListMoveDownBtn })
                Pin(c, TR);

            // Quick Convert / AV1AN bottom rows
            Pin(quickEncTabControl, ALL);
            Pin(outputPath, BLR);
            Pin(containers, BR);
            Pin(label30, BL);
            Pin(encCustomArgsIn, BL);
            Pin(encCustomArgsOut, BLR);
            Pin(av1anTabControl, ALL);
            Pin(av1anOutputPath, BLR);
            Pin(av1anContainer, BR);

            // Log: monospace, borderless, roomier
            logTbox.BorderStyle = BorderStyle.None;
            logTbox.Font = new Font(FontFamily.Families.Any(f => f.Name == Theme.MonoFont) ? Theme.MonoFont : "Consolas", 9f);

            // Theme everything, then the primary action
            Theme.Apply(this);
            Theme.StyleButton(runBtn, primary: true);
            runBtn.Font = new Font(Theme.UiFont, 11f, FontStyle.Bold);
            runBtn.EnabledChanged += (s, e) => { runBtn.BackColor = runBtn.Enabled ? Theme.Accent : Theme.Input; };
            runBtn.BackColor = runBtn.Enabled ? Theme.Accent : Theme.Input;

            InitPresetsUi();
            InitPreviewUi();
            InitDragDropAnywhere();
            HookDpiChanged();

            ResumeLayout(true);
        }

        readonly System.Collections.Generic.Dictionary<Control, ManualAnchor> anchors = new System.Collections.Generic.Dictionary<Control, ManualAnchor>();

        ManualAnchor AnchorsFor(Control parent)
        {
            if (!anchors.TryGetValue(parent, out ManualAnchor m))
                anchors[parent] = m = ManualAnchor.Attach(parent, PageDesignSize(parent));
            return m;
        }

        /// <summary> Main TabList pages were all designed at 682x382; their reported size during construction is unreliable. </summary>
        Size? PageDesignSize(Control c)
        {
            if (!(c is Cyotek.Windows.Forms.TabListPage))
                return null;

            // Derive the applied font/DPI scale from a control with known designer bounds (fileList: 676x326 in a 682x382 page)
            SizeF f = new SizeF(fileList.Width / 676f, fileList.Height / 326f);
            if (f.Width < 0.5f || f.Height < 0.5f || f.Width > 4f || f.Height > 4f) f = new SizeF(1, 1);
            return new Size((int)Math.Round(682 * f.Width), (int)Math.Round(382 * f.Height));
        }

        /// <summary> Sets an anchor that is honored even inside third party tab pages. </summary>
        void Pin(Control c, AnchorStyles a)
        {
            if (c.Parent == null) return;
            AnchorsFor(c.Parent).Add(c, a);
        }

        /// <summary> Anchors children of a page based on where they sit: wide ones stretch, tall ones grow, bottom rows stick to the bottom, right aligned ones follow the right edge. </summary>
        void AutoAnchor(Control parent)
        {
            Size ps = PageDesignSize(parent) ?? parent.ClientSize;

            if (ps.Width < 50 || ps.Height < 50)
                return;

            foreach (Control c in parent.Controls)
            {
                if (c is TabPage || c.Dock != DockStyle.None)
                {
                    AutoAnchor(c);
                    continue;
                }

                bool nearRight = ps.Width - c.Right <= 16;
                bool nearBottom = ps.Height - c.Bottom <= 16;
                bool wide = c.Width >= ps.Width * 0.6;
                bool tall = c.Height >= ps.Height * 0.45;
                bool lowerHalf = c.Top > ps.Height * 0.5;

                AnchorStyles a = AnchorStyles.Left;

                if (wide && nearRight) a |= AnchorStyles.Right;
                else if (nearRight && c.Left > ps.Width * 0.5) a = AnchorStyles.Right;

                if (tall) a |= AnchorStyles.Top | AnchorStyles.Bottom;
                else if (nearBottom && lowerHalf) a |= AnchorStyles.Bottom;
                else a |= AnchorStyles.Top;

                Pin(c, a);

                if (c.Controls.Count > 0)
                    AutoAnchor(c);
            }
        }

        void HookDpiChanged()
        {
            try { HookDpiChangedInternal(); } catch { } // DpiChanged needs .NET 4.7+ (absent in the Mono preview)
        }

        void HookDpiChangedInternal()
        {
            // WinForms rescales every control when moved to a monitor with another scale factor; rebase our manual anchors afterwards
            DpiChanged += (s, e) => BeginInvoke((Action)(() =>
            {
                foreach (ManualAnchor m in anchors.Values) m.Rebase();
                FitMinimumSizeToScreen();
            }));
        }

        Size designMinimum;

        /// <summary> Keeps the minimum size from exceeding small or heavily scaled screens (e.g. 1080p at 150%). </summary>
        void FitMinimumSizeToScreen()
        {
            if (designMinimum.IsEmpty) designMinimum = MinimumSize;
            Rectangle work = Screen.FromControl(this).WorkingArea;
            MinimumSize = new Size(Math.Min(designMinimum.Width, (int)(work.Width * 0.95)), Math.Min(designMinimum.Height, (int)(work.Height * 0.95)));
        }

        void RestoreWindowState()
        {
            FitMinimumSizeToScreen();
            Rectangle work = Screen.FromControl(this).WorkingArea;
            float scale = GetDpiScale();
            int w = Config.GetInt("winWidth", 0);
            int h = Config.GetInt("winHeight", 0);

            if (w <= 0 || h <= 0)  // First run: open roomier than the old fixed window
            {
                w = (int)(1500 * scale);
                h = (int)(900 * scale);
            }

            w = Math.Max(MinimumSize.Width, Math.Min(w, work.Width));
            h = Math.Max(MinimumSize.Height, Math.Min(h, work.Height));
            Bounds = new Rectangle(work.Left + (work.Width - w) / 2, work.Top + (work.Height - h) / 2, w, h);

            if (Config.GetBool("winMaximized", false))
                WindowState = FormWindowState.Maximized;
        }

        float GetDpiScale()
        {
            try { return GetDeviceDpi() / 96f; }
            catch { using (Graphics g = CreateGraphics()) return g.DpiX / 96f; }
        }

        int GetDeviceDpi() => DeviceDpi; // separate method so a missing API (Mono preview) is catchable

        void SaveWindowState()
        {
            bool max = WindowState == FormWindowState.Maximized;
            Rectangle b = max || WindowState == FormWindowState.Minimized ? RestoreBounds : Bounds;
            Config.Set("winMaximized", max.ToString());
            Config.Set("winWidth", b.Width.ToString());
            Config.Set("winHeight", b.Height.ToString());
        }
    }
}
