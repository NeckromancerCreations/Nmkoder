using Nmkoder.Extensions;
using Nmkoder.IO;
using Nmkoder.UI;
using Nmkoder.UI.Tasks;
using Nmkoder.Utils;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Nmkoder.Forms
{
    /// <summary> Nmkoder 2: before/after comparison of the current Quick Convert settings on a chosen frame. </summary>
    public class CompareForm : Form
    {
        readonly SplitCompareView view = new SplitCompareView();
        readonly TrackBar timeBar = new TrackBar();
        readonly Label timeLabel = new Label();
        readonly Button encodeBtn = new Button();
        readonly ComboBox zoomBox = new ComboBox();
        readonly Label statusLabel = new Label();
        readonly Label hintLabel = new Label();
        CancellationTokenSource cts;
        double rangeStart, rangeDur;

        public CompareForm()
        {
            Text = "Compare Before / After";
            SuspendLayout();
            AutoScaleDimensions = new SizeF(6F, 13F);  // laid out in Microsoft Sans Serif 8.25 units like the designer forms
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(920, 600);
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            Icon = Program.mainForm?.Icon;
            BackColor = Theme.Background;

            var top = new TableLayoutPanel { Dock = DockStyle.Top, Height = 44, ColumnCount = 6, RowCount = 1, Padding = new Padding(8, 6, 8, 6), BackColor = Theme.Surface };
            top.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var posLabel = new Label { Text = "Position:", AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Theme.TextDim, Margin = new Padding(0, 0, 6, 0) };
            timeBar.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            timeBar.TickStyle = TickStyle.None;
            timeBar.Minimum = 0;
            timeBar.Maximum = 1000;
            timeBar.SmallChange = 5;
            timeBar.LargeChange = 50;
            timeBar.BackColor = Theme.Surface;
            timeBar.Scroll += (s, e) => UpdateTimeLabel();
            timeLabel.AutoSize = true;
            timeLabel.Anchor = AnchorStyles.Left;
            timeLabel.ForeColor = Theme.Text;
            var zoomLabel = new Label { Text = "Zoom:", AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Theme.TextDim, Margin = new Padding(8, 0, 6, 0) };
            zoomBox.DropDownStyle = ComboBoxStyle.DropDownList;
            zoomBox.Items.AddRange(new object[] { "Fit", "100%", "200%", "400%" });
            zoomBox.SelectedIndex = 0;
            zoomBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            zoomBox.SelectedIndexChanged += (s, e) => view.SetZoom(zoomBox.SelectedIndex == 0 ? 0f : new[] { 0f, 1f, 2f, 4f }[zoomBox.SelectedIndex]);
            encodeBtn.Text = "Encode sample here";
            encodeBtn.AutoSize = true;
            encodeBtn.Anchor = AnchorStyles.Left;
            encodeBtn.Margin = new Padding(8, 0, 0, 0);
            encodeBtn.Click += async (s, e) => await EncodeOrCancel();

            top.Controls.Add(posLabel, 0, 0);
            top.Controls.Add(timeBar, 1, 0);
            top.Controls.Add(timeLabel, 2, 0);
            top.Controls.Add(zoomLabel, 3, 0);
            top.Controls.Add(zoomBox, 4, 0);
            top.Controls.Add(encodeBtn, 5, 0);

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 30, Padding = new Padding(10, 6, 10, 6), BackColor = Theme.Surface };
            statusLabel.Dock = DockStyle.Fill;
            statusLabel.ForeColor = Theme.Text;
            hintLabel.Dock = DockStyle.Right;
            hintLabel.AutoSize = true;
            hintLabel.ForeColor = Theme.TextDim;
            hintLabel.Text = "Drag to move the divider · Mouse wheel to zoom · Right drag to pan · Space to flip sides";
            bottom.Controls.Add(statusLabel);
            bottom.Controls.Add(hintLabel);

            view.Dock = DockStyle.Fill;
            view.ZoomChanged += z => { int i = Array.IndexOf(new[] { 1f, 2f, 4f }, z); zoomBox.SelectedIndex = i >= 0 ? i + 1 : 0; };

            Controls.Add(view);
            Controls.Add(bottom);
            Controls.Add(top);

            ResumeLayout(false);
            Theme.Apply(this);
            MinimumSize = new Size(Size.Width * 2 / 3, Size.Height * 2 / 3);
            Theme.StyleButton(encodeBtn, primary: true);

            KeyDown += (s, e) => { if (e.KeyCode == Keys.Space) { view.Flip(); e.Handled = true; } if (e.KeyCode == Keys.Escape) Close(); };
            FormClosing += (s, e) => cts?.Cancel();
            Shown += async (s, e) => await EncodeOrCancel();

            (rangeStart, rangeDur) = EncodePreview.GetEncodeRange();
            timeBar.Value = 333; // a third in: past intros, usually representative
            UpdateTimeLabel();
        }

        double SelectedTime => rangeStart + rangeDur * timeBar.Value / 1000.0;

        void UpdateTimeLabel()
        {
            timeLabel.Text = FormatUtils.Time(TimeSpan.FromSeconds(SelectedTime), false);
        }

        async Task EncodeOrCancel()
        {
            if (cts != null)
            {
                cts.Cancel();
                return;
            }

            string problem = EncodePreview.CheckCanPreview();

            if (problem != null)
            {
                statusLabel.Text = problem;
                return;
            }

            cts = new CancellationTokenSource();
            encodeBtn.Text = "Cancel";
            timeBar.Enabled = false;
            statusLabel.Text = $"Encoding a 2 second sample at {timeLabel.Text} with {EncodePreview.DescribeSettings()}...";

            try
            {
                EncodePreview.CompareResult r = await EncodePreview.MakeCompare(SelectedTime, cts.Token);
                view.SetImages(r.Original, r.Encoded, "Original", "Encoded: " + r.Settings);
                double kbps = r.SampleBytes * 8 / 1000.0 / Math.Max(0.1, r.SampleSeconds);
                double speed = r.SampleSeconds / Math.Max(0.01, r.EncodeSeconds);
                statusLabel.Text = $"Sample: {FormatUtils.Bytes(r.SampleBytes)} for {r.SampleSeconds:0.#} s (about {kbps:0} kbps, starts on a keyframe so a bit high) · encoded at {speed:0.##}x realtime · {r.Original.Width}x{r.Original.Height}";
            }
            catch (OperationCanceledException)
            {
                statusLabel.Text = "Cancelled.";
            }
            catch (Exception ex)
            {
                statusLabel.Text = ex.Message;
                Logger.Log($"Compare preview failed: {ex.Message}", true);
            }
            finally
            {
                cts = null;

                if (!IsDisposed)
                {
                    encodeBtn.Text = "Encode sample here";
                    timeBar.Enabled = true;
                }
            }
        }
    }

    /// <summary> Draws two same-sized images with a draggable vertical divider: left of it the first image, right of it the second. </summary>
    public class SplitCompareView : Control
    {
        Bitmap left, right;
        string leftLabel = "", rightLabel = "";
        float split = 0.5f;
        float zoom; // 0 = fit
        PointF center = new PointF(0.5f, 0.5f); // image coords (0..1) shown at the view center when zoomed
        bool draggingSplit, panning;
        Point panStart;
        PointF centerStart;

        public event Action<float> ZoomChanged;

        public SplitCompareView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(14, 14, 16);
            Cursor = Cursors.VSplit;
        }

        public void SetImages(Bitmap a, Bitmap b, string aLabel, string bLabel)
        {
            left?.Dispose();
            right?.Dispose();
            left = a;
            right = b;
            leftLabel = aLabel;
            rightLabel = bLabel;
            Invalidate();
        }

        public void Flip()
        {
            (left, right) = (right, left);
            (leftLabel, rightLabel) = (rightLabel, leftLabel);
            Invalidate();
        }

        public void SetZoom(float z)
        {
            zoom = z;
            Invalidate();
        }

        RectangleF ImageRect()
        {
            if (left == null) return RectangleF.Empty;

            if (zoom <= 0)
            {
                float s = Math.Min((float)Width / left.Width, (float)Height / left.Height);
                float w = left.Width * s, h = left.Height * s;
                return new RectangleF((Width - w) / 2, (Height - h) / 2, w, h);
            }

            float dpi = DeviceDpiSafe() / 96f;
            float zw = left.Width * zoom / dpi, zh = left.Height * zoom / dpi; // 100% = one image pixel per physical screen pixel
            return new RectangleF(Width / 2f - center.X * zw, Height / 2f - center.Y * zh, zw, zh);
        }

        float DeviceDpiSafe()
        {
            try { return GetDpi(); } catch { return 96f; }
        }

        float GetDpi() => DeviceDpi;

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);

            if (left == null || right == null)
            {
                TextRenderer.DrawText(g, "Encoding a sample...", Font, ClientRectangle, Theme.TextDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            RectangleF r = ImageRect();
            g.InterpolationMode = zoom >= 1 ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            float splitX = Width * split;

            g.SetClip(new RectangleF(0, 0, splitX, Height));
            g.DrawImage(left, r);
            g.SetClip(new RectangleF(splitX, 0, Width - splitX, Height));
            g.DrawImage(right, r);  // the encode may be scaled; drawing into the same rect keeps both aligned
            g.ResetClip();

            using (var pen = new Pen(Color.FromArgb(220, 255, 255, 255), 2))
                g.DrawLine(pen, splitX, 0, splitX, Height);

            using (var handle = new SolidBrush(Theme.Accent))
                g.FillEllipse(handle, splitX - 7, Height / 2f - 7, 14, 14);

            DrawTag(g, leftLabel, new Point(10, 10), false);
            DrawTag(g, rightLabel, new Point(Width - 10, 10), true);
        }

        void DrawTag(Graphics g, string text, Point p, bool alignRight)
        {
            Size s = TextRenderer.MeasureText(text, Font);
            var rect = new Rectangle(alignRight ? p.X - s.Width - 12 : p.X, p.Y, s.Width + 12, s.Height + 6);
            using (var b = new SolidBrush(Color.FromArgb(170, 0, 0, 0)))
                g.FillRectangle(b, rect);
            TextRenderer.DrawText(g, text, Font, rect, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();

            if (e.Button == MouseButtons.Left)
            {
                draggingSplit = true;
                SetSplit(e.X);
            }
            else if (e.Button == MouseButtons.Right || e.Button == MouseButtons.Middle)
            {
                panning = zoom > 0;
                panStart = e.Location;
                centerStart = center;
                Cursor = Cursors.SizeAll;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (draggingSplit)
                SetSplit(e.X);

            if (panning && left != null)
            {
                RectangleF r = ImageRect();
                center = new PointF(Clamp01(centerStart.X - (e.X - panStart.X) / r.Width), Clamp01(centerStart.Y - (e.Y - panStart.Y) / r.Height));
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            draggingSplit = false;
            panning = false;
            Cursor = Cursors.VSplit;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (left == null) return;
            float[] steps = { 0f, 1f, 2f, 4f };
            int i = Array.IndexOf(steps, zoom);
            int ni = Math.Max(0, Math.Min(steps.Length - 1, i + (e.Delta > 0 ? 1 : -1)));

            if (ni == i) return;

            // Zoom toward the cursor
            RectangleF r = ImageRect();
            if (r.Width > 0 && r.Contains(e.Location))
                center = new PointF(Clamp01((e.X - r.X) / r.Width), Clamp01((e.Y - r.Y) / r.Height));

            zoom = steps[ni];
            ZoomChanged?.Invoke(zoom);
            Invalidate();
        }

        void SetSplit(int x)
        {
            split = Math.Max(0f, Math.Min(1f, (float)x / Math.Max(1, Width)));
            Invalidate();
        }

        static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                left?.Dispose();
                right?.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
