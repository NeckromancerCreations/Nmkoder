using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Nmkoder.UI
{
    /// <summary>
    /// Central dark theme for Nmkoder 2. Remaps the legacy hardcoded designer colors to a modern palette,
    /// applies a dark title bar, flattens borders and styles buttons. Call Theme.Apply(form) once per form.
    /// </summary>
    public static class Theme
    {
        // Palette
        public static readonly Color Background = Color.FromArgb(24, 24, 27);     // window
        public static readonly Color Surface = Color.FromArgb(34, 34, 38);        // cards / panels
        public static readonly Color SurfaceAlt = Color.FromArgb(40, 40, 45);     // nested tab pages
        public static readonly Color Input = Color.FromArgb(46, 46, 52);          // text boxes, combos, lists
        public static readonly Color Border = Color.FromArgb(62, 62, 70);
        public static readonly Color Hover = Color.FromArgb(58, 58, 66);
        public static readonly Color Text = Color.FromArgb(236, 236, 240);
        public static readonly Color TextDim = Color.FromArgb(160, 160, 170);
        public static readonly Color Accent = Color.FromArgb(56, 132, 255);
        public static readonly Color AccentHover = Color.FromArgb(82, 150, 255);
        public static readonly Color AccentDim = Color.FromArgb(36, 86, 170);

        public static readonly string UiFont = "Segoe UI";
        public static readonly string MonoFont = "Cascadia Mono";

        static readonly Dictionary<int, Color> colorMap = new Dictionary<int, Color>
        {
            { Color.FromArgb(32, 32, 32).ToArgb(), Background },
            { Color.FromArgb(48, 48, 48).ToArgb(), Surface },
            { Color.FromArgb(45, 45, 45).ToArgb(), SurfaceAlt },
            { Color.FromArgb(64, 64, 64).ToArgb(), Input },
            { Color.FromArgb(63, 63, 70).ToArgb(), Hover },
            { Color.FromArgb(67, 67, 70).ToArgb(), Border },
            { Color.White.ToArgb(), Text },
            { Color.Silver.ToArgb(), TextDim },
            { Color.DodgerBlue.ToArgb(), Accent },
            { Color.FromArgb(0, 122, 204).ToArgb(), Accent },
            { Color.FromArgb(28, 151, 234).ToArgb(), AccentHover },
        };

        static Color Map(Color c)
        {
            if (c.IsEmpty || c == Color.Transparent) return c;
            return colorMap.TryGetValue(c.ToArgb(), out Color m) ? m : c;
        }

        public static void Apply(Form form)
        {
            NormalizeScaling(form);

            form.BackColor = Map(form.BackColor);
            if (form.BackColor == SystemColors.Control)
                form.BackColor = Background;

            ApplyRecursive(form);

            if (form.IsHandleCreated)
                SetDarkTitleBar(form.Handle);
            else
                form.HandleCreated += (s, e) => SetDarkTitleBar(((Form)s).Handle);

            form.ControlAdded += (s, e) => ApplyRecursive(e.Control, true);
        }

        public static void ApplyRecursive(Control parent, bool includeSelf = false)
        {
            if (includeSelf)
                Style(parent);

            foreach (Control c in parent.Controls)
            {
                Style(c);
                ApplyRecursive(c);
            }
        }

        static void Style(Control c)
        {
            try
            {
                c.BackColor = Map(c.BackColor);
                c.ForeColor = Map(c.ForeColor);

                if (c.BackColor == SystemColors.Control || c.BackColor == SystemColors.Window)
                    c.BackColor = c is TextBoxBase || c is ComboBox || c is ListView || c is ListBox || c is NumericUpDown ? Input : Surface;
                if (c.ForeColor == SystemColors.ControlText || c.ForeColor == SystemColors.WindowText)
                    c.ForeColor = Text;

                switch (c)
                {
                    case Button b:
                        StyleButton(b);
                        break;
                    case TextBox tb:
                        if (tb.BorderStyle == BorderStyle.Fixed3D) tb.BorderStyle = BorderStyle.FixedSingle;
                        break;
                    case ListView lv:
                        lv.BorderStyle = BorderStyle.None;
                        break;
                    case CheckBox cb:
                        if (cb.FlatStyle == FlatStyle.Standard) cb.FlatStyle = FlatStyle.Flat;
                        cb.FlatAppearance.BorderColor = Border;
                        cb.FlatAppearance.CheckedBackColor = Accent;
                        break;
                    case NumericUpDown nud:
                        nud.BorderStyle = BorderStyle.FixedSingle;
                        break;
                    case DataGridView dgv:
                        dgv.BackgroundColor = Input;
                        dgv.GridColor = Border;
                        dgv.BorderStyle = BorderStyle.None;
                        dgv.EnableHeadersVisualStyles = false;
                        dgv.DefaultCellStyle.BackColor = Input;
                        dgv.DefaultCellStyle.ForeColor = Text;
                        dgv.DefaultCellStyle.SelectionBackColor = AccentDim;
                        dgv.DefaultCellStyle.SelectionForeColor = Text;
                        dgv.ColumnHeadersDefaultCellStyle.BackColor = Surface;
                        dgv.ColumnHeadersDefaultCellStyle.ForeColor = TextDim;
                        dgv.RowHeadersDefaultCellStyle.BackColor = Surface;
                        dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
                        break;
                    case HTAlt.WinForms.HTTabControl ht:
                        StyleHtTabs(ht);
                        break;
                    case HTAlt.WinForms.HTProgressBar pb:
                        pb.BackColor = Input;
                        pb.BarColor = Accent;
                        break;
                }
            }
            catch { }
        }

        public static void StyleButton(Button b, bool primary = false)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.FlatAppearance.BorderSize = primary ? 0 : 1;
            b.FlatAppearance.BorderColor = Border;
            b.Cursor = Cursors.Hand;

            if (primary)
            {
                b.BackColor = Accent;
                b.ForeColor = Color.White;
                b.FlatAppearance.MouseOverBackColor = AccentHover;
                b.FlatAppearance.MouseDownBackColor = AccentDim;
            }
            else
            {
                if (b.BackColor == Color.Transparent || b.BackgroundImage != null)
                    b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = Hover;
                b.FlatAppearance.MouseDownBackColor = Border;
            }
        }

        static void StyleHtTabs(HTAlt.WinForms.HTTabControl t)
        {
            t.BackgroundColor = SurfaceAlt;
            t.SelectedTabColor = Accent;
            t.SelectedTabButtonColor = AccentHover;
            t.HoverTabColor = AccentDim;
            t.HoverTabButtonColor = AccentHover;
            t.BorderTabLineColor = Accent;
            t.UnselectedTabColor = Input;
            t.UnselectedBorderTabLineColor = Input;
            t.UnderBorderTabLineColor = Border;
            t.HoverUnselectedTabButtonColor = Hover;
            t.UpDownBackColor = Input;
            t.TextColor = Text;

            foreach (TabPage p in t.TabPages)
            {
                p.BackColor = SurfaceAlt;
                p.ForeColor = Text;
            }
        }

        #region DPI scaling

        /// <summary>
        /// Makes the layout match the monitor DPI and switches the form to Segoe UI, verifying each step.
        /// All designer forms here were laid out with Microsoft Sans Serif 8.25 at 100% (AutoScaleDimensions 6x13).
        /// Step 1: WinForms should already have scaled the layout by the DPI in InitializeComponent; if it did not, do it.
        /// Step 2: switching to Segoe UI 9 should make WinForms rescale by the font size ratio; if it did not, do it.
        /// Idempotent: a second call does nothing. Call right after InitializeComponent, before other layout code.
        /// </summary>
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Form, object> normalized = new System.Runtime.CompilerServices.ConditionalWeakTable<Form, object>();

        public static void NormalizeScaling(Form form)
        {
            if (form.AutoScaleMode != AutoScaleMode.Font || normalized.TryGetValue(form, out _))
                return;

            normalized.Add(form, null);

            try
            {
                const float designH = 13f, designW = 6f;
                SizeF dims = form.AutoScaleDimensions;
                SizeF cur = form.CurrentAutoScaleDimensions; // measured now, at the monitor DPI
                string log = $"UI scale [{form.Name}]: designer {designW}x{designH}, stored {dims.Width:0.#}x{dims.Height:0.#}, measured {cur.Width:0.#}x{cur.Height:0.#}";

                // Step 1: DPI
                if (Math.Abs(dims.Height - designH) < 0.5f && Math.Abs(cur.Height - designH) > 0.5f)
                {
                    float fx = cur.Width / designW, fy = cur.Height / designH;
                    form.Scale(new SizeF(fx, fy));
                    log += $", DPI scaled by us x{fy:0.00}";
                }

                form.AutoScaleDimensions = cur;

                // Step 2: font
                if (form.Font.Name != UiFont)
                {
                    float oldH = form.Font.GetHeight(96f);
                    Size before = form.ClientSize;
                    form.Font = new Font(UiFont, 9f);
                    float wanted = form.Font.GetHeight(96f) / oldH;   // ≈ 1.19 (Segoe UI 9 vs MS Sans Serif 8.25)
                    float got = before.Height > 0 ? (float)form.ClientSize.Height / before.Height : 1f;

                    if (Math.Abs(got - wanted) > 0.06f)
                    {
                        form.Scale(new SizeF(wanted / got, wanted / got));
                        log += $", font rescale x{wanted:0.00} (WinForms did x{got:0.00}, fixed)";
                    }
                    else
                    {
                        log += $", font rescale x{got:0.00} by WinForms";
                    }

                    form.AutoScaleDimensions = form.CurrentAutoScaleDimensions;
                }

                Nmkoder.IO.Logger.Log(log, true);
            }
            catch (Exception e)
            {
                Nmkoder.IO.Logger.Log($"UI scale [{form.Name}] failed: {e.Message}", true);
            }
        }

        #endregion

        #region Dark title bar (Windows 10 1809+ / Windows 11)

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19;
        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        const int DWMWA_CAPTION_COLOR = 35;

        public static void SetDarkTitleBar(IntPtr hwnd)
        {
            try
            {
                int on = 1;
                if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, 4) != 0)
                    DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref on, 4);

                int caption = ColorTranslator.ToWin32(Background); // Windows 11 only, ignored elsewhere
                DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref caption, 4);
            }
            catch { }
        }

        #endregion
    }
}
