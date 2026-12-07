using Nmkoder.IO;
using Nmkoder.UI;
using Nmkoder.UI.Tasks;
using Nmkoder.Utils;
using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace Nmkoder.Forms
{
    /// <summary> Nmkoder 2: "Compare before/after" and "Estimate output size" on the Quick Convert video tab. </summary>
    partial class MainForm
    {
        Button compareBtn, estimateBtn;
        Label estimateLabel;
        CancellationTokenSource estimateCts;
        bool estimateShown;

        void InitPreviewUi()
        {
            float fx = encVidCodec.Width / 250f, fy = encVidCodec.Height / 23f;
            int h = encVidCodec.Height + (int)(4 * fy);
            Control tab = encVidCodec.Parent;

            compareBtn = new Button { Text = "Compare before / after…", Bounds = new Rectangle((int)(7 * fx), (int)(222 * fy), (int)(205 * fx), h) };
            estimateBtn = new Button { Text = "Estimate output size", Bounds = new Rectangle(compareBtn.Right + (int)(8 * fx), compareBtn.Top, (int)(205 * fx), h) };
            estimateLabel = new Label
            {
                AutoSize = false,
                AutoEllipsis = true,
                Bounds = new Rectangle(compareBtn.Left, compareBtn.Bottom + (int)(6 * fy), tab.ClientSize.Width - compareBtn.Left - (int)(7 * fx), (int)(20 * fy)),
                ForeColor = Theme.TextDim,
                BackColor = Color.Transparent,
                Text = "Preview a frame or get a size estimate using a few short sample encodes with these exact settings.",
            };

            tab.Controls.Add(compareBtn);
            tab.Controls.Add(estimateBtn);
            tab.Controls.Add(estimateLabel);
            Theme.StyleButton(compareBtn);
            Theme.StyleButton(estimateBtn);
            Pin(compareBtn, BL);
            Pin(estimateBtn, BL);
            Pin(estimateLabel, BLR);

            compareBtn.Click += (s, e) => OpenCompare();
            estimateBtn.Click += async (s, e) => await EstimateOrCancel();

            // Mark an estimate as outdated when settings that affect size change
            EventHandler stale = (s, e) => MarkEstimateStale();
            encVidCodec.SelectedIndexChanged += stale;
            encQualMode.SelectedIndexChanged += stale;
            encVidQuality.ValueChanged += stale;
            encVidPreset.SelectedIndexChanged += stale;
            encVidColors.SelectedIndexChanged += stale;
            encVidFps.TextChanged += stale;
            encScaleW.TextChanged += stale;
            encScaleH.TextChanged += stale;
            encCropMode.SelectedIndexChanged += stale;
            encAudCodec.SelectedIndexChanged += stale;
            encAudQuality.ValueChanged += stale;
            encAudChannels.SelectedIndexChanged += stale;
        }

        void OpenCompare()
        {
            string problem = EncodePreview.CheckCanPreview();

            if (problem != null)
            {
                UiUtils.ShowMessageBox(problem, UiUtils.MessageType.Message);
                return;
            }

            using (var f = new CompareForm())
                f.ShowDialog(this);
        }

        async System.Threading.Tasks.Task EstimateOrCancel()
        {
            if (estimateCts != null)
            {
                estimateCts.Cancel();
                return;
            }

            if (TrackList.current?.File == null)
            {
                SetEstimateText("Load a file first.", false);
                return;
            }

            estimateCts = new CancellationTokenSource();
            estimateBtn.Text = "Cancel estimate";
            var progress = new Progress<string>(t => SetEstimateText(t, false));

            try
            {
                EncodePreview.SizeEstimate est = await EncodePreview.EstimateSize(progress, estimateCts.Token);
                string parts = est.AudioBytes > 0
                    ? $"video {FormatUtils.Bytes(est.VideoBytes)} at {est.VideoKbps:0} kbps + audio {FormatUtils.Bytes(est.AudioBytes)}"
                    : $"video at {est.VideoKbps:0} kbps";
                long src = TrackList.current.File.Size;
                string ratio = src > 0 ? $" ({(double)est.TotalBytes / src * 100:0}% of the source)" : "";
                SetEstimateText($"Estimated output: about {FormatUtils.Bytes(est.TotalBytes)}{ratio}. {parts}, from {est.Method}.", true);
                Logger.Log($"Size estimate: {FormatUtils.Bytes(est.TotalBytes)} ({EncodePreview.DescribeSettings()}, {est.Method})");
            }
            catch (OperationCanceledException)
            {
                SetEstimateText("Estimate cancelled.", false);
            }
            catch (Exception ex)
            {
                SetEstimateText("Could not estimate: " + ex.Message, false);
                Logger.Log($"Size estimate failed: {ex.Message}", true);
            }
            finally
            {
                estimateCts = null;
                estimateBtn.Text = "Estimate output size";
            }
        }

        void SetEstimateText(string text, bool isResult)
        {
            estimateShown = isResult;
            estimateLabel.ForeColor = isResult ? Theme.Text : Theme.TextDim;
            estimateLabel.Text = text;
        }

        void MarkEstimateStale()
        {
            if (!estimateShown || estimateCts != null)
                return;

            estimateShown = false;
            estimateLabel.ForeColor = Theme.TextDim;
            estimateLabel.Text = estimateLabel.Text.TrimEnd('.') + ". Settings changed since, estimate again for an updated number.";
        }

        public void ResetEstimate()
        {
            if (estimateLabel == null || estimateCts != null) return;
            SetEstimateText("Preview a frame or get a size estimate using a few short sample encodes with these exact settings.", false);
        }
    }
}
