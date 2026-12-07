using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Nmkoder.UI
{
    /// <summary>
    /// Deterministic anchoring for containers whose children WinForms does not re-layout reliably
    /// (pages hosted in third party tab controls). Captures each child's bounds against the container's
    /// size at registration time and recomputes them whenever the container resizes.
    /// </summary>
    public class ManualAnchor
    {
        class Entry { public Control C; public AnchorStyles A; public Rectangle B; }

        readonly Control container;
        Size baseSize;
        readonly List<Entry> entries = new List<Entry>();

        ManualAnchor(Control container, Size? designSize)
        {
            this.container = container;
            baseSize = designSize ?? container.ClientSize;
            container.SizeChanged += (s, e) => Apply();
        }

        public static ManualAnchor Attach(Control container, Size? designSize = null) => new ManualAnchor(container, designSize);

        public void Add(Control c, AnchorStyles a)
        {
            entries.RemoveAll(x => x.C == c);
            entries.Add(new Entry { C = c, A = a, B = c.Bounds });
            c.Anchor = AnchorStyles.Top | AnchorStyles.Left; // we own the layout now
        }

        /// <summary> Re-captures current bounds as the new baseline (after WinForms rescales everything for a DPI change). </summary>
        public void Rebase()
        {
            baseSize = container.ClientSize;
            foreach (Entry e in entries)
                e.B = e.C.Bounds;
        }

        /// <summary> While true, size changes are ignored (used while the whole form is being rescaled). </summary>
        public static bool Suspended;

        /// <summary> Scales the stored baseline after the container and its children were scaled by Control.Scale. </summary>
        public void ScaleBy(float f)
        {
            baseSize = new Size((int)Math.Round(baseSize.Width * f), (int)Math.Round(baseSize.Height * f));
            foreach (Entry e in entries)
                e.B = new Rectangle((int)Math.Round(e.B.X * f), (int)Math.Round(e.B.Y * f), (int)Math.Round(e.B.Width * f), (int)Math.Round(e.B.Height * f));
        }

        public void Apply()
        {
            if (Suspended) return;

            Size s = container.ClientSize;
            if (s.Width < 10 || s.Height < 10) return;
            int dw = s.Width - baseSize.Width, dh = s.Height - baseSize.Height;

            container.SuspendLayout();
            foreach (Entry e in entries)
            {
                Rectangle r = e.B;
                bool l = e.A.HasFlag(AnchorStyles.Left), rt = e.A.HasFlag(AnchorStyles.Right);
                bool t = e.A.HasFlag(AnchorStyles.Top), b = e.A.HasFlag(AnchorStyles.Bottom);
                if (l && rt) r.Width += dw; else if (rt) r.X += dw; else if (!l) r.X += dw / 2;
                if (t && b) r.Height += dh; else if (b) r.Y += dh; else if (!t) r.Y += dh / 2;
                if (r.Width < 1) r.Width = 1;
                if (r.Height < 1) r.Height = 1;
                if (e.C.Bounds != r) e.C.Bounds = r;
            }
            container.ResumeLayout(true);
        }
    }
}
