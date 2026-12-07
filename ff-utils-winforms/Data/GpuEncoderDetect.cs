using Nmkoder.IO;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Threading.Tasks;
using VC = Nmkoder.Data.CodecUtils.VideoCodec;

namespace Nmkoder.Data
{
    /// <summary>
    /// Finds out which hardware encoders actually work on this PC by asking FFmpeg to encode one tiny frame with each.
    /// Results are cached in the config and re-checked only when the GPU list or the ffmpeg.exe build changes.
    /// </summary>
    static class GpuEncoderDetect
    {
        public static readonly Dictionary<VC, string> GpuEncoders = new Dictionary<VC, string>
        {
            { VC.H264Nvenc, "h264_nvenc" }, { VC.H265Nvenc, "hevc_nvenc" }, { VC.Av1Nvenc, "av1_nvenc" },
            { VC.H264Qsv, "h264_qsv" }, { VC.HevcQsv, "hevc_qsv" }, { VC.Av1Qsv, "av1_qsv" },
            { VC.H264Amf, "h264_amf" }, { VC.HevcAmf, "hevc_amf" }, { VC.Av1Amf, "av1_amf" },
        };

        static HashSet<VC> available;
        public static string GpuNames { get; private set; } = "";

        public static bool IsGpu(VC c) => GpuEncoders.ContainsKey(c);

        public static bool IsAvailable(VC c) => !IsGpu(c) || available == null || available.Contains(c);

        /// <summary> Returns the available GPU encoders. Blocks for a second or two the first time only. </summary>
        public static HashSet<VC> Detect(bool forceRescan = false)
        {
            if (available != null && !forceRescan)
                return available;

            string ffmpeg = Path.Combine(Paths.GetBinPath(), "ffmpeg.exe");

            if (!File.Exists(ffmpeg))
            {
                Logger.Log("GPU encoder detection skipped: ffmpeg.exe not found.", true);
                return available = null;
            }

            GpuNames = GetGpuNames();
            FileInfo fi = new FileInfo(ffmpeg);
            string signature = $"{fi.Length}-{fi.LastWriteTimeUtc.Ticks}-{GpuNames}".GetHashCode().ToString();
            string cached = Config.Get("gpuEncCache", "");

            if (!forceRescan && cached.Contains("|") && cached.Split('|')[0] == signature)
            {
                available = new HashSet<VC>(cached.Split('|')[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => Enum.TryParse(s, out VC v) ? (VC?)v : null).Where(v => v.HasValue).Select(v => v.Value));
                return available;
            }

            var tasks = GpuEncoders.Select(kv => Task.Run(() => (kv.Key, Test(ffmpeg, kv.Value)))).ToArray();
            Task.WaitAll(tasks, TimeSpan.FromSeconds(25));
            available = new HashSet<VC>(tasks.Where(t => t.Status == TaskStatus.RanToCompletion && t.Result.Item2).Select(t => t.Result.Key));

            Config.Set("gpuEncCache", $"{signature}|{string.Join(",", available)}");
            Logger.Log($"GPU: {(GpuNames.Length > 0 ? GpuNames : "unknown")}. Hardware encoders available: {(available.Count > 0 ? string.Join(", ", available.Select(v => GpuEncoders[v])) : "none")}");
            return available;
        }

        static bool Test(string ffmpeg, string encoder)
        {
            try
            {
                string pix = encoder.EndsWith("_qsv") ? "nv12" : "yuv420p";
                var psi = new ProcessStartInfo(ffmpeg, $"-hide_banner -loglevel error -f lavfi -i color=black:s=320x240:r=30 -frames:v 3 -pix_fmt {pix} -c:v {encoder} -f null -")
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true,
                };

                using (Process p = Process.Start(psi))
                {
                    p.StandardError.ReadToEndAsync();
                    p.StandardOutput.ReadToEndAsync();

                    if (!p.WaitForExit(15000))
                    {
                        try { p.Kill(); } catch { }
                        return false;
                    }

                    return p.ExitCode == 0;
                }
            }
            catch
            {
                return false;
            }
        }

        static string GetGpuNames()
        {
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                    return string.Join(" + ", s.Get().Cast<ManagementObject>().Select(o => o["Name"]?.ToString()).Where(n => !string.IsNullOrWhiteSpace(n)));
            }
            catch
            {
                return "";
            }
        }
    }
}
