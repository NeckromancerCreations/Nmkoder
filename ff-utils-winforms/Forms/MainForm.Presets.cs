using Nmkoder.Data;
using Nmkoder.IO;
using Nmkoder.UI;
using Nmkoder.UI.Tasks;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using VC = Nmkoder.Data.CodecUtils.VideoCodec;

namespace Nmkoder.Forms
{
    /// <summary> Nmkoder 2: one click Quick Convert presets (built in + user saved). </summary>
    partial class MainForm
    {
        ComboBox presetBox;
        Button presetSaveBtn, presetDeleteBtn;
        List<EncodePreset> presets = new List<EncodePreset>();
        bool applyingPreset;

        void InitPresetsUi()
        {
            int h = encVidCodec.Height;
            float s = h / 23f;

            presetDeleteBtn = new Button { Text = "Delete", Size = new Size((int)(64 * s), h), Font = new Font(Theme.UiFont, 9f) };
            presetSaveBtn = new Button { Text = "Save as preset…", Size = new Size((int)(118 * s), h), Font = new Font(Theme.UiFont, 9f) };
            presetBox = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Input,
                ForeColor = Theme.Text,
                Font = new Font(Theme.UiFont, 9f),
                Width = (int)(250 * s),
                DropDownWidth = (int)(330 * s),
            };

            Control page = quickConvertPage;
            int right = quickEncTabControl.Right;
            int top = quickEncTabControl.Top + 1;
            presetDeleteBtn.Location = new Point(right - presetDeleteBtn.Width, top);
            presetSaveBtn.Location = new Point(presetDeleteBtn.Left - presetSaveBtn.Width - 6, top);
            presetBox.Location = new Point(presetSaveBtn.Left - presetBox.Width - 6, top);

            foreach (Control c in new Control[] { presetBox, presetSaveBtn, presetDeleteBtn })
            {
                page.Controls.Add(c);
                c.BringToFront();
                Pin(c, TR);
            }

            Theme.StyleButton(presetSaveBtn);
            Theme.StyleButton(presetDeleteBtn);
            ToolTip tip = new ToolTip();
            tip.SetToolTip(presetBox, "Pick a preset to fill in all Quick Convert settings at once.");
            tip.SetToolTip(presetSaveBtn, "Save the current Quick Convert settings as your own preset.");
            tip.SetToolTip(presetDeleteBtn, "Delete the selected custom preset.");

            presetBox.SelectedIndexChanged += (o, e) => { if (!applyingPreset && presetBox.SelectedIndex > 0) ApplyPreset(presets[presetBox.SelectedIndex - 1]); UpdatePresetButtons(); };
            presetSaveBtn.Click += (o, e) => SaveCurrentAsPreset();
            presetDeleteBtn.Click += (o, e) => DeleteSelectedPreset();

            // Right click the encoder dropdown to re-check GPU encoders (new GPU, new driver, new FFmpeg build)
            var menu = new ContextMenuStrip { BackColor = Theme.Surface, ForeColor = Theme.Text, ShowImageMargin = false };
            menu.Items.Add("Rescan hardware (GPU) encoders", null, (o, e) => { QuickConvertUi.LoadVideoCodecList(rescan: true); Logger.Log("Hardware encoders rescanned."); });
            encVidCodec.ContextMenuStrip = menu;
            tip.SetToolTip(encVidCodec, "Right click to rescan GPU encoders.");

        }

        void ReloadPresetList(string select = null)
        {
            applyingPreset = true;
            presets = Presets.All();
            presetBox.Items.Clear();
            presetBox.Items.Add("Presets…");
            presetBox.Items.AddRange(presets.Cast<object>().ToArray());
            int i = select == null ? -1 : presets.FindIndex(p => p.Name == select);
            presetBox.SelectedIndex = i >= 0 ? i + 1 : 0;
            applyingPreset = false;
            UpdatePresetButtons();
        }

        void UpdatePresetButtons()
        {
            presetDeleteBtn.Enabled = presetBox.SelectedIndex > 0 && !presets[presetBox.SelectedIndex - 1].BuiltIn;
        }

        void ApplyPreset(EncodePreset p)
        {
            try
            {
                applyingPreset = true;

                // Video encoder: first available from the preference list
                VC? codec = p.VideoCodecs.Select(n => Enum.TryParse(n, out VC v) ? (VC?)v : null)
                    .FirstOrDefault(v => v.HasValue && QuickConvertUi.VideoCodecList.Contains(v.Value));

                if (codec.HasValue)
                    QuickConvertUi.SelectVideoCodec(codec.Value);
                else if (p.VideoCodecs.Count > 0)
                    Logger.Log($"Preset \"{p.Name}\": none of its video encoders are available on this PC ({string.Join(", ", p.VideoCodecs)}).");

                // Container (before quality, since validation may swap codecs)
                if (p.Container != null && Enum.TryParse(p.Container, true, out Containers.Container cont))
                    containers.SelectedIndex = (int)cont;

                if (p.QualityMode != null && Enum.TryParse(p.QualityMode, out QuickConvert.QualityMode qm))
                    encQualMode.SelectedIndex = (int)qm;

                if (p.Quality.HasValue)
                {
                    encVidQuality.Value = Math.Max(encVidQuality.Minimum, Math.Min(encVidQuality.Maximum, p.Quality.Value));
                    encVidQuality.Text = encVidQuality.Value.ToString();
                }

                SelectByText(encVidPreset, p.SpeedPreset);
                SelectByText(encVidColors, p.ColorFormat);

                if (p.FrameRate != null) encVidFps.Text = p.FrameRate;
                if (p.ScaleW != null) encScaleW.Text = p.ScaleW;
                if (p.ScaleH != null) encScaleH.Text = p.ScaleH;

                if (p.AudioCodec != null && Enum.TryParse(p.AudioCodec, out CodecUtils.AudioCodec ac))
                    encAudCodec.SelectedIndex = (int)ac;

                if (p.AudioBitrate.HasValue && encAudQuality.Enabled)
                {
                    encAudQuality.Value = Math.Max(encAudQuality.Minimum, Math.Min(encAudQuality.Maximum, p.AudioBitrate.Value));
                    encAudQuality.Text = encAudQuality.Value.ToString(); // the encoder reads .Text, which can lag behind .Value
                }

                if (p.AudioChannelsIndex.HasValue && p.AudioChannelsIndex.Value < encAudChannels.Items.Count)
                    encAudChannels.SelectedIndex = p.AudioChannelsIndex.Value;

                if (p.SubtitleCodec != null && Enum.TryParse(p.SubtitleCodec, out CodecUtils.SubtitleCodec sc))
                    encSubCodec.SelectedIndex = (int)sc;

                if (p.CustomArgsIn != null) encCustomArgsIn.Text = p.CustomArgsIn;
                if (p.CustomArgsOut != null) encCustomArgsOut.Text = p.CustomArgsOut;

                QuickConvertUi.ValidateContainer();
                Logger.Log($"Applied preset: {p.Name}{(codec.HasValue ? $" ({encVidCodec.Text})" : "")}");
            }
            catch (Exception e)
            {
                Logger.Log($"Failed to apply preset: {e.Message}");
            }
            finally
            {
                applyingPreset = false;
            }
        }

        static void SelectByText(ComboBox box, string text)
        {
            if (string.IsNullOrWhiteSpace(text) || !box.Enabled)
                return;

            for (int i = 0; i < box.Items.Count; i++)
            {
                if (box.Items[i].ToString().Equals(text, StringComparison.OrdinalIgnoreCase)) { box.SelectedIndex = i; return; }
            }

            for (int i = 0; i < box.Items.Count; i++)
            {
                if (box.Items[i].ToString().IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0) { box.SelectedIndex = i; return; }
            }
        }

        EncodePreset CaptureCurrent(string name)
        {
            return new EncodePreset
            {
                Name = name,
                VideoCodecs = new List<string> { QuickConvertUi.CodecAt(encVidCodec.SelectedIndex).ToString() },
                QualityMode = ((QuickConvert.QualityMode)Math.Max(0, encQualMode.SelectedIndex)).ToString(),
                Quality = encVidQuality.Enabled ? encVidQuality.Value : (decimal?)null,
                SpeedPreset = encVidPreset.Enabled ? encVidPreset.Text : null,
                ColorFormat = encVidColors.Enabled ? encVidColors.Text : null,
                FrameRate = encVidFps.Text,
                ScaleW = encScaleW.Text,
                ScaleH = encScaleH.Text,
                AudioCodec = ((CodecUtils.AudioCodec)Math.Max(0, encAudCodec.SelectedIndex)).ToString(),
                AudioBitrate = encAudQuality.Enabled ? encAudQuality.Value : (decimal?)null,
                AudioChannelsIndex = encAudChannels.Enabled ? encAudChannels.SelectedIndex : (int?)null,
                SubtitleCodec = ((CodecUtils.SubtitleCodec)Math.Max(0, encSubCodec.SelectedIndex)).ToString(),
                Container = ((Containers.Container)Math.Max(0, containers.SelectedIndex)).ToString(),
                CustomArgsIn = encCustomArgsIn.Text,
                CustomArgsOut = encCustomArgsOut.Text,
            };
        }

        void SaveCurrentAsPreset()
        {
            string suggested = presetBox.SelectedIndex > 0 && !presets[presetBox.SelectedIndex - 1].BuiltIn ? presets[presetBox.SelectedIndex - 1].Name : "My preset";
            PromptForm form = new PromptForm("Save Preset", "Name for this preset (an existing custom preset with the same name is replaced):", suggested);

            if (form.ShowDialog() != DialogResult.OK || string.IsNullOrWhiteSpace(form.EnteredText))
                return;

            string name = form.EnteredText.Trim();

            if (Presets.BuiltIns().Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                UiUtils.ShowMessageBox("That name belongs to a built in preset. Please pick another name.", UiUtils.MessageType.Warning);
                return;
            }

            List<EncodePreset> user = Presets.LoadUser();
            user.RemoveAll(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            user.Add(CaptureCurrent(name));
            Presets.SaveUser(user);
            ReloadPresetList(name);
            Logger.Log($"Saved preset: {name}");
        }

        void DeleteSelectedPreset()
        {
            if (presetBox.SelectedIndex < 1)
                return;

            EncodePreset sel = presets[presetBox.SelectedIndex - 1];

            if (sel.BuiltIn)
                return;

            if (MessageBox.Show($"Delete the preset \"{sel.Name}\"?", "Delete Preset", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            List<EncodePreset> user = Presets.LoadUser();
            user.RemoveAll(p => p.Name == sel.Name);
            Presets.SaveUser(user);
            ReloadPresetList();
        }
    }
}
