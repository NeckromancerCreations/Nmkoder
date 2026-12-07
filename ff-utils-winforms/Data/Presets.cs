using Newtonsoft.Json;
using Nmkoder.IO;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AC = Nmkoder.Data.CodecUtils.AudioCodec;
using QM = Nmkoder.UI.Tasks.QuickConvert.QualityMode;
using SC = Nmkoder.Data.CodecUtils.SubtitleCodec;
using VC = Nmkoder.Data.CodecUtils.VideoCodec;

namespace Nmkoder.Data
{
    /// <summary> A saved set of Quick Convert settings. Null fields are left unchanged when applied. </summary>
    public class EncodePreset
    {
        public string Name { get; set; }
        [JsonIgnore] public bool BuiltIn { get; set; }

        /// <summary> Video encoders in order of preference; the first one available on this PC is used. </summary>
        public List<string> VideoCodecs { get; set; } = new List<string>();
        public string QualityMode { get; set; }
        public decimal? Quality { get; set; }
        public string SpeedPreset { get; set; }
        public string ColorFormat { get; set; }
        public string FrameRate { get; set; }
        public string ScaleW { get; set; }
        public string ScaleH { get; set; }
        public string AudioCodec { get; set; }
        public decimal? AudioBitrate { get; set; }
        public int? AudioChannelsIndex { get; set; }
        public string SubtitleCodec { get; set; }
        public string Container { get; set; }
        public string CustomArgsIn { get; set; }
        public string CustomArgsOut { get; set; }

        public override string ToString() => BuiltIn ? Name : $"{Name}  (custom)";
    }

    public static class Presets
    {
        static string FilePath => Path.Combine(Paths.GetDataPath(), "presets.json");

        public static List<EncodePreset> BuiltIns()
        {
            List<string> gpuHevc = new[] { VC.H265Nvenc, VC.HevcAmf, VC.HevcQsv, VC.Libx265 }.Select(c => c.ToString()).ToList();
            List<string> gpuAv1 = new[] { VC.Av1Nvenc, VC.Av1Amf, VC.Av1Qsv, VC.LibSvtAv1 }.Select(c => c.ToString()).ToList();

            var list = new List<EncodePreset>
            {
                new EncodePreset { Name = "Remux (copy all streams, no re-encode)", VideoCodecs = { VC.CopyVideo.ToString() },
                    AudioCodec = AC.CopyAudio.ToString(), SubtitleCodec = SC.CopySubs.ToString(), Container = "Mkv" },

                new EncodePreset { Name = "Discord (fits under 10 MB)", VideoCodecs = { VC.Libx264.ToString() }, QualityMode = QM.TargetMbytes.ToString(), Quality = 9.5m,
                    SpeedPreset = "slow", AudioCodec = AC.Aac.ToString(), AudioBitrate = 96, SubtitleCodec = SC.StripSubs.ToString(), Container = "Mp4" },

                new EncodePreset { Name = "High quality H.264 (YouTube upload)", VideoCodecs = { VC.Libx264.ToString() }, QualityMode = QM.Crf.ToString(), Quality = 17,
                    SpeedPreset = "slow", AudioCodec = AC.Aac.ToString(), AudioBitrate = 320, Container = "Mp4" },

                new EncodePreset { Name = "Fast GPU HEVC (best available GPU)", VideoCodecs = gpuHevc, QualityMode = QM.Crf.ToString(), Quality = 24,
                    AudioCodec = AC.Opus.ToString(), AudioBitrate = 128, SubtitleCodec = SC.CopySubs.ToString(), Container = "Mkv" },

                new EncodePreset { Name = "Fast GPU AV1 (best available GPU)", VideoCodecs = gpuAv1, QualityMode = QM.Crf.ToString(),
                    AudioCodec = AC.Opus.ToString(), AudioBitrate = 128, SubtitleCodec = SC.CopySubs.ToString(), Container = "Mkv" },

                new EncodePreset { Name = "Archive AV1 (SVT, small and high quality)", VideoCodecs = { VC.LibSvtAv1.ToString() }, QualityMode = QM.Crf.ToString(), Quality = 26,
                    ColorFormat = "10 bit", AudioCodec = AC.Opus.ToString(), AudioBitrate = 160, SubtitleCodec = SC.CopySubs.ToString(), Container = "Mkv" },

                new EncodePreset { Name = "Small HEVC (x265, good for old TV rips)", VideoCodecs = { VC.Libx265.ToString() }, QualityMode = QM.Crf.ToString(), Quality = 22,
                    SpeedPreset = "slow", AudioCodec = AC.Opus.ToString(), AudioBitrate = 96, SubtitleCodec = SC.CopySubs.ToString(), Container = "Mkv" },
            };

            list.ForEach(p => p.BuiltIn = true);
            return list;
        }

        public static List<EncodePreset> LoadUser()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonConvert.DeserializeObject<List<EncodePreset>>(File.ReadAllText(FilePath)) ?? new List<EncodePreset>();
            }
            catch (Exception e)
            {
                Logger.Log($"Failed to load presets: {e.Message}");
            }

            return new List<EncodePreset>();
        }

        public static void SaveUser(List<EncodePreset> presets)
        {
            try
            {
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(presets.Where(p => !p.BuiltIn).ToList(), Formatting.Indented,
                    new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }));
            }
            catch (Exception e)
            {
                Logger.Log($"Failed to save presets: {e.Message}");
            }
        }

        public static List<EncodePreset> All() => BuiltIns().Concat(LoadUser()).ToList();
    }
}
