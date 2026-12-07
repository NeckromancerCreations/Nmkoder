using Nmkoder.Data.Colors;
using Nmkoder.Extensions;
using Nmkoder.IO;
using System.Collections.Generic;

namespace Nmkoder.Data.Codecs.Video
{
    /// <summary>
    /// Shared base for hardware encoders (NVENC / Quick Sync / AMF). Subclasses only describe the encoder;
    /// rate control and argument assembly live here.
    /// </summary>
    abstract class GpuEncoder : IEncoder
    {
        public Streams.Stream.StreamType Type { get; } = Streams.Stream.StreamType.Video;
        public string Name { get { return GetType().Name; } }
        public abstract string FriendlyName { get; }
        public abstract string FfmpegName { get; }
        public abstract string[] Presets { get; }
        public virtual int PresetDefault { get; } = 0;
        public abstract List<PixelFormats> ColorFormats { get; }
        public int ColorFormatDefault { get; } = 0;
        public int QMin { get; } = 0;
        public virtual int QMax { get; } = 51;
        public abstract int QDefault { get; }
        public virtual string QInfo { get { return $"Constant quality (0-{QMax} - Lower is better)"; } }
        public virtual string PresetInfo { get; } = "Left = Better quality, right = faster";

        public bool SupportsTwoPass { get; } = false;
        public bool ForceTwoPass { get; } = false;
        public bool DoesNotEncode { get; } = false;
        public bool IsFixedFormat { get; } = false;
        public bool IsSequence { get; } = false;

        /// <summary> Constant quality args for value q (q > 0). </summary>
        protected abstract string QualityArgs(int q);
        /// <summary> Lossless or best possible args (q == 0). </summary>
        protected virtual string LosslessArgs() => QualityArgs(1);
        protected abstract string PresetArgs(string preset);
        protected virtual string ExtraArgs() => "";
        protected int Clamp(int q) => q > QMax ? QMax : q;

        public CodecArgs GetArgs(Dictionary<string, string> encArgs = null, MediaFile mediaFile = null, Pass pass = Pass.OneOfOne)
        {
            encArgs = encArgs ?? new Dictionary<string, string>();
            bool vbr = encArgs.ContainsKey("qMode") && (UI.Tasks.QuickConvert.QualityMode)encArgs["qMode"].GetInt() != UI.Tasks.QuickConvert.QualityMode.Crf;
            int q = encArgs.ContainsKey("q") ? encArgs["q"].GetInt() : QDefault;
            int br = encArgs.ContainsKey("bitrate") ? encArgs["bitrate"].GetInt() : 0;
            string preset = encArgs.ContainsKey("preset") ? encArgs["preset"] : Presets[PresetDefault];
            string pixFmt = encArgs.ContainsKey("pixFmt") ? encArgs["pixFmt"] : PixFmtUtils.GetFormat(ColorFormats[ColorFormatDefault]).Name;
            string g = mediaFile != null ? CodecUtils.GetKeyIntArg(mediaFile, Config.GetInt(Config.Key.DefaultKeyIntSecs)) : "";
            string rc = vbr ? VbrArgs(br) : (q > 0 ? QualityArgs(q) : LosslessArgs());
            string cust = encArgs.ContainsKey("custom") ? encArgs["custom"] : "";
            return new CodecArgs($"-c:v {FfmpegName} {rc} {PresetArgs(preset)} {ExtraArgs()} {g} -pix_fmt {pixFmt} {cust}");
        }

        protected virtual string VbrArgs(int br) => $"-b:v {br}k -maxrate {br * 2}k -bufsize {br * 2}k";
    }

    #region NVIDIA NVENC (AV1 needs RTX 40 series or newer)

    class Av1Nvenc : GpuEncoder
    {
        public override string FriendlyName => "AV1 (NVIDIA NVENC)";
        public override string FfmpegName => "av1_nvenc";
        public override string[] Presets { get; } = new string[] { "p7", "p6", "p5", "p4", "p3", "p2", "p1" };
        public override int PresetDefault { get; } = 1;
        public override List<PixelFormats> ColorFormats { get; } = new List<PixelFormats>() { PixelFormats.Yuv420P8, PixelFormats.P010 };
        public override int QMax { get; } = 63;
        public override int QDefault => 30;
        protected override string QualityArgs(int q) => $"-rc vbr -b:v 0 -cq {q}";
        protected override string PresetArgs(string p) => $"-preset {p} -tune hq";
        protected override string ExtraArgs() => "-multipass qres -rc-lookahead 32 -spatial-aq 1";
    }

    #endregion

    #region Intel Quick Sync (QSV)

    abstract class QsvEncoder : GpuEncoder
    {
        public override string[] Presets { get; } = new string[] { "veryslow", "slower", "slow", "medium", "fast", "faster", "veryfast" };
        public override int PresetDefault { get; } = 2;
        public override string QInfo => $"ICQ quality (1-{QMax} - Lower is better)";
        protected override string QualityArgs(int q) => $"-global_quality {q}";
        protected override string PresetArgs(string p) => $"-preset {p}";
        protected override string VbrArgs(int br) => $"-b:v {br}k -maxrate {br * 2}k -bufsize {br * 4}k";
    }

    class H264Qsv : QsvEncoder
    {
        public override string FriendlyName => "H.264 / AVC (Intel Quick Sync)";
        public override string FfmpegName => "h264_qsv";
        public override List<PixelFormats> ColorFormats { get; } = new List<PixelFormats>() { PixelFormats.Nv12 };
        public override int QDefault => 21;
    }

    class HevcQsv : QsvEncoder
    {
        public override string FriendlyName => "H.265 / HEVC (Intel Quick Sync)";
        public override string FfmpegName => "hevc_qsv";
        public override List<PixelFormats> ColorFormats { get; } = new List<PixelFormats>() { PixelFormats.Nv12, PixelFormats.P010 };
        public override int QDefault => 23;
    }

    class Av1Qsv : QsvEncoder
    {
        public override string FriendlyName => "AV1 (Intel Quick Sync)";
        public override string FfmpegName => "av1_qsv";
        public override List<PixelFormats> ColorFormats { get; } = new List<PixelFormats>() { PixelFormats.Nv12, PixelFormats.P010 };
        public override int QMax { get; } = 255;
        public override int QDefault => 90;
    }

    #endregion

    #region AMD AMF

    abstract class AmfEncoder : GpuEncoder
    {
        public override string[] Presets { get; } = new string[] { "quality", "balanced", "speed" };
        public override string PresetInfo { get; } = "Quality / Balanced / Speed";
        public override string QInfo => $"Constant QP (0-{QMax} - Lower is better)";
        protected override string PresetArgs(string p) => $"-quality {p}";
        protected override string VbrArgs(int br) => $"-rc vbr_peak -b:v {br}k -maxrate {br * 2}k -bufsize {br * 2}k";
    }

    class H264Amf : AmfEncoder
    {
        public override string FriendlyName => "H.264 / AVC (AMD AMF)";
        public override string FfmpegName => "h264_amf";
        public override List<PixelFormats> ColorFormats { get; } = new List<PixelFormats>() { PixelFormats.Yuv420P8, PixelFormats.Nv12 };
        public override int QDefault => 20;
        protected override string QualityArgs(int q) => $"-rc cqp -qp_i {q} -qp_p {Clamp(q + 2)} -qp_b {Clamp(q + 4)}";
    }

    class HevcAmf : AmfEncoder
    {
        public override string FriendlyName => "H.265 / HEVC (AMD AMF)";
        public override string FfmpegName => "hevc_amf";
        public override List<PixelFormats> ColorFormats { get; } = new List<PixelFormats>() { PixelFormats.Yuv420P8, PixelFormats.Nv12, PixelFormats.P010 };
        public override int QDefault => 22;
        protected override string QualityArgs(int q) => $"-rc cqp -qp_i {q} -qp_p {Clamp(q + 2)}";
    }

    class Av1Amf : AmfEncoder
    {
        public override string FriendlyName => "AV1 (AMD AMF)";
        public override string FfmpegName => "av1_amf";
        public override List<PixelFormats> ColorFormats { get; } = new List<PixelFormats>() { PixelFormats.Yuv420P8, PixelFormats.Nv12, PixelFormats.P010 };
        public override int QMax { get; } = 255;
        public override int QDefault => 100;
        protected override string QualityArgs(int q) => $"-rc cqp -qp_i {q} -qp_p {Clamp(q + 8)}";
    }

    #endregion
}
