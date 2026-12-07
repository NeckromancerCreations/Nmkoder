using Nmkoder.Data;
using Nmkoder.Data.Codecs;
using Nmkoder.Data.Streams;
using Nmkoder.Data.Ui;
using Nmkoder.Extensions;
using Nmkoder.Forms;
using Nmkoder.IO;
using Nmkoder.Utils;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using static Nmkoder.UI.Tasks.QuickConvertUi;

namespace Nmkoder.UI.Tasks
{
    /// <summary>
    /// Nmkoder 2: short sample encodes with the exact Quick Convert settings, used for the before/after compare view
    /// and for estimating the output size before encoding.
    /// </summary>
    static class EncodePreview
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static string WorkDir => Path.Combine(Path.GetTempPath(), "nmkoder-preview");

        #region Sample building

        /// <summary> The range of the source that will actually be encoded (respects time based trim settings), in seconds. </summary>
        public static (double start, double duration) GetEncodeRange()
        {
            MediaFile f = TrackList.current.File;
            double total = f.DurationMs / 1000.0;
            TrimForm.TrimSettings t = CurrentTrim;

            if (t != null && !t.IsUnset)
            {
                if (t.TrimMode == TrimForm.TrimSettings.Mode.FrameNumbers)
                {
                    double fps = f.VideoStreams.Count > 0 ? f.VideoStreams[0].Rate.GetFloat() : 0;
                    if (fps > 0) return (t.StartTime / fps, Math.Min(total, t.Duration / fps));
                }
                else
                {
                    return (t.StartTime / 1000.0, Math.Min(total - t.StartTime / 1000.0, t.Duration / 1000.0));
                }
            }

            return (0, total);
        }

        public static string CheckCanPreview()
        {
            if (TrackList.current?.File == null) return "Load a video first.";
            if (TrackList.current.File.VideoStreams.Count < 1) return "The loaded file has no video track.";
            if (TrackList.current.File.IsDirectory) return "Previews are not available for image sequence input.";
            IEncoder enc = CodecUtils.GetCodec(GetCurrentCodecV());
            if (enc.DoesNotEncode) return "The video is copied without re-encoding, so there is nothing to preview.";
            if (enc.IsSequence) return "Previews are not available for image sequence output.";
            return null;
        }

        static string F(double d) => d.ToString("0.###", Inv);

        static async Task<(string args, string ext)> BuildSampleArgs(double start, double duration, string outPathNoExt, bool encode)
        {
            IEncoder vCodec = CodecUtils.GetCodec(GetCurrentCodecV());
            bool crf = (QuickConvert.QualityMode)Program.mainForm.encQualModeBox.SelectedIndex == QuickConvert.QualityMode.Crf;
            CodecArgs codecArgs = vCodec.GetArgs(GetVideoArgsFromUi(!crf), TrackList.current.File, Pass.OneOfOne);
            string vf = await GetVideoFilterArgs(vCodec, encode ? codecArgs : null, true, forSample: true);
            string maps = await TrackList.GetMapArgs(vCodec, true, false, vf.Length > 0);
            string firstMap = maps.Contains("-map ") ? "-map " + maps.Split(new[] { "-map " }, StringSplitOptions.RemoveEmptyEntries)[0].Trim() : "";
            string seek = duration > 0 ? $"-ss {F(start)} -t {F(duration)}" : $"-ss {F(start)}";
            string inFiles = TrackList.GetInputFilesString().Replace("-i \"", $"{seek} -i \"");
            string custIn = Program.mainForm.customArgsInBox.Text.Trim();

            if (encode)
            {
                string ext = vCodec is Data.Codecs.Video.Gif ? ".gif" : ".mkv";
                return ($"-hide_banner -loglevel error -y {custIn} {inFiles} {vf} {firstMap} {codecArgs.Arguments} -an -sn -dn -map_metadata -1 -map_chapters -1 {(outPathNoExt + ext).Wrap()}", ext);
            }

            // Reference frame: same filters (crop, scale, fps, burned subs) but no encoding
            return ($"-hide_banner -loglevel error -y {custIn} {inFiles} {vf} {firstMap} -frames:v 1 -pix_fmt rgb24 -f image2 {(outPathNoExt + ".png").Wrap()}", ".png");
        }

        #endregion

        #region Process helpers

        static string FfmpegPath => Path.Combine(Paths.GetBinPath(), "ffmpeg.exe");
        static string FfprobePath => Path.Combine(Paths.GetBinPath(), "ffprobe.exe");

        /// <summary> Runs a tool and returns (exitCode, stdout, stderr). Killed if the token is cancelled. </summary>
        static Task<(int code, string stdout, string stderr)> Run(string exe, string args, CancellationToken ct)
        {
            return Task.Run(() =>
            {
                var psi = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                    WorkingDirectory = WorkDir,
                };

                using (Process p = Process.Start(psi))
                {
                    try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                    var so = p.StandardOutput.ReadToEndAsync();
                    var se = p.StandardError.ReadToEndAsync();

                    while (!p.WaitForExit(100))
                    {
                        if (ct.IsCancellationRequested)
                        {
                            try { p.Kill(); } catch { }
                            p.WaitForExit(3000);
                            throw new OperationCanceledException();
                        }
                    }

                    return (p.ExitCode, so.Result, se.Result);
                }
            });
        }

        static Bitmap LoadBitmapUnlocked(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read))
            using (var img = Image.FromStream(fs))
                return new Bitmap(img);
        }

        #endregion

        #region Compare

        public class CompareResult
        {
            public Bitmap Original;
            public Bitmap Encoded;
            public long SampleBytes;
            public double SampleSeconds;
            public double EncodeSeconds;
            public string Settings;
        }

        /// <summary> Encodes ~2 seconds around 'time' with the current settings and returns the frame at 'time' from source and encode. </summary>
        public static async Task<CompareResult> MakeCompare(double time, CancellationToken ct)
        {
            Directory.CreateDirectory(WorkDir);
            string id = DateTime.Now.Ticks.ToString();
            double start = Math.Max(0, time - 1.0);
            double len = 2.0;
            string basePath = Path.Combine(WorkDir, "cmp-" + id);

            var (refArgs, _) = await BuildSampleArgs(time, 0, basePath + "-src", false);
            var (encArgs, ext) = await BuildSampleArgs(start, len, basePath + "-enc", true);

            var refRun = await Run(FfmpegPath, refArgs, ct);
            if (refRun.code != 0 || !File.Exists(basePath + "-src.png"))
                throw new Exception("Could not grab the source frame: " + LastLine(refRun.stderr));

            Stopwatch sw = Stopwatch.StartNew();
            var encRun = await Run(FfmpegPath, encArgs, ct);
            sw.Stop();
            string sample = basePath + "-enc" + ext;

            if (encRun.code != 0 || !File.Exists(sample))
                throw new Exception("The sample encode failed: " + LastLine(encRun.stderr));

            string offset = F(time - start);
            var frameRun = await Run(FfmpegPath, $"-hide_banner -loglevel error -y -i {sample.Wrap()} -ss {offset} -frames:v 1 -pix_fmt rgb24 -f image2 {(basePath + "-encf.png").Wrap()}", ct);

            if (frameRun.code != 0 || !File.Exists(basePath + "-encf.png")) // Very short or VFR samples: fall back to the last decodable frame
                frameRun = await Run(FfmpegPath, $"-hide_banner -loglevel error -y -sseof -0.5 -i {sample.Wrap()} -frames:v 1 -pix_fmt rgb24 -f image2 {(basePath + "-encf.png").Wrap()}", ct);

            if (!File.Exists(basePath + "-encf.png"))
                throw new Exception("Could not decode the encoded sample: " + LastLine(frameRun.stderr));

            var result = new CompareResult
            {
                Original = LoadBitmapUnlocked(basePath + "-src.png"),
                Encoded = LoadBitmapUnlocked(basePath + "-encf.png"),
                SampleBytes = new FileInfo(sample).Length,
                SampleSeconds = Math.Min(len, GetEncodeRange().duration + GetEncodeRange().start - start),
                EncodeSeconds = sw.Elapsed.TotalSeconds,
                Settings = DescribeSettings(),
            };

            TryDelete(basePath + "-src.png", basePath + "-encf.png", sample);
            return result;
        }

        public static string DescribeSettings()
        {
            var form = Program.mainForm;
            string q = form.encQualModeBox.SelectedIndex == 0 ? $"q {form.encVidQualityBox.Value}" : form.encQualModeBox.Text + " " + form.encVidQualityBox.Value;
            string preset = form.encVidPresetBox.Enabled && form.encVidPresetBox.Text.Length > 0 ? $", preset {form.encVidPresetBox.Text}" : "";
            return $"{form.encVidCodecsBox.Text}, {q}{preset}";
        }

        #endregion

        #region Size estimate

        public class SizeEstimate
        {
            public long VideoBytes, AudioBytes, TotalBytes;
            public double VideoKbps, AudioKbps, Seconds;
            public int Samples;
            public string Method;
        }

        public static async Task<SizeEstimate> EstimateSize(IProgress<string> progress, CancellationToken ct)
        {
            Directory.CreateDirectory(WorkDir);
            var (rangeStart, dur) = GetEncodeRange();

            if (dur <= 0.1)
                throw new Exception("Could not determine the video duration.");

            var est = new SizeEstimate { Seconds = dur };
            est.AudioKbps = EstimateAudioKbps();
            est.AudioBytes = (long)(est.AudioKbps * 1000 / 8 * dur);

            var mode = (QuickConvert.QualityMode)Program.mainForm.encQualModeBox.SelectedIndex;
            IEncoder vCodec = CodecUtils.GetCodec(GetCurrentCodecV());

            if (vCodec.DoesNotEncode)
            {
                VideoStream vs = TrackList.current.File.VideoStreams.FirstOrDefault();
                double kbps = vs != null && vs.Kbits > 0 ? vs.Kbits : Math.Max(0, TrackList.current.File.TotalKbits - est.AudioKbps);
                est.VideoKbps = vCodec is Data.Codecs.Video.StripVideo ? 0 : kbps;
                est.Method = "source bitrate (video is copied)";
            }
            else if (mode == QuickConvert.QualityMode.TargetMbytes)
            {
                double mb = (double)Program.mainForm.encVidQualityBox.Value;
                est.TotalBytes = (long)(mb * 1024 * 1024);
                est.VideoBytes = Math.Max(0, est.TotalBytes - est.AudioBytes);
                est.VideoKbps = est.VideoBytes * 8 / 1000.0 / dur;
                est.Method = "target file size";
                return est;
            }
            else if (mode == QuickConvert.QualityMode.TargetKbps)
            {
                est.VideoKbps = GetVideoKbpsPublic();
                est.Method = "target bitrate";
            }
            else
            {
                await EstimateVideoFromSamples(est, rangeStart, dur, progress, ct);
            }

            est.VideoBytes = (long)(est.VideoKbps * 1000 / 8 * dur);
            est.TotalBytes = (long)((est.VideoBytes + est.AudioBytes) * 1.005); // container overhead
            return est;
        }

        static async Task EstimateVideoFromSamples(SizeEstimate est, double rangeStart, double dur, IProgress<string> progress, CancellationToken ct)
        {
            double sampleLen = Math.Min(dur, 4.0);
            int count = dur <= 8 ? 1 : dur < 120 ? 3 : dur < 1200 ? 5 : 7;
            double keyintSecs = Math.Max(1, Config.GetInt(Config.Key.DefaultKeyIntSecs));

            double restBytes = 0, restSecs = 0, keyBytes = 0;
            int keyCount = 0;
            Stopwatch sw = Stopwatch.StartNew();

            for (int i = 0; i < count; i++)
            {
                ct.ThrowIfCancellationRequested();
                double pos = count == 1 ? rangeStart : rangeStart + (dur - sampleLen) * (i + 0.5) / count;
                string eta = i > 0 ? $", about {FormatUtils.Time(TimeSpan.FromSeconds(sw.Elapsed.TotalSeconds / i * (count - i)), false)} left" : "";
                progress?.Report($"Encoding sample {i + 1} of {count}{eta}...");

                string basePath = Path.Combine(WorkDir, $"est-{DateTime.Now.Ticks}-{i}");
                var (args, ext) = await BuildSampleArgs(pos, sampleLen, basePath, true);
                var run = await Run(FfmpegPath, args, ct);
                string sample = basePath + ext;

                if (run.code != 0 || !File.Exists(sample))
                    throw new Exception("A sample encode failed: " + LastLine(run.stderr));

                // Per packet sizes: the first keyframe of each sample is not representative (real encodes only get one every few seconds)
                var probe = await Run(FfprobePath, $"-v error -select_streams v:0 -show_entries packet=pts_time,duration_time,size,flags -of csv=p=0 {sample.Wrap()}", ct);
                List<(double pts, long size, bool key)> packets = ParsePackets(probe.stdout);

                if (packets.Count < 2)
                {
                    restBytes += new FileInfo(sample).Length;
                    restSecs += sampleLen;
                }
                else
                {
                    var first = packets.OrderBy(p => p.pts).First();
                    keyBytes += first.size;
                    keyCount++;
                    restBytes += packets.Where(p => !p.Equals(first)).Sum(p => p.size);
                    double frameDur = sampleLen / packets.Count;
                    restSecs += Math.Max(frameDur, sampleLen - frameDur);
                }

                TryDelete(sample);
            }

            double restKbps = restBytes * 8 / 1000.0 / Math.Max(0.001, restSecs);
            double keyKbps = keyCount > 0 ? (keyBytes / keyCount) * 8 / 1000.0 / keyintSecs : 0;
            est.VideoKbps = restKbps + keyKbps;
            est.Samples = count;
            est.Method = $"{count} sample{(count > 1 ? "s" : "")} of {F(sampleLen)} s";
        }

        static List<(double pts, long size, bool key)> ParsePackets(string csv)
        {
            var list = new List<(double, long, bool)>();

            foreach (string line in csv.SplitIntoLines())
            {
                string[] t = line.Trim().Split(',');
                if (t.Length < 3) continue;
                // Field order from ffprobe: pts_time, duration_time, size, flags
                double.TryParse(t[0], NumberStyles.Float, Inv, out double pts);
                long size = 0;
                bool key = false;

                foreach (string tok in t.Skip(1))
                {
                    if (tok.StartsWith("K")) key = true;
                    else if (!tok.Contains(".") && long.TryParse(tok, out long s)) size = s;
                }

                if (size > 0) list.Add((pts, size, key));
            }

            return list;
        }

        static double EstimateAudioKbps()
        {
            CodecUtils.AudioCodec ac = GetCurrentCodecA();
            List<StreamListEntry> checkedEntries = Program.mainForm.streamList.Items.Cast<ListViewItem>().Where(x => x.Checked).Select(x => (StreamListEntry)x.Tag).ToList();
            List<AudioStream> streams = checkedEntries.Where(x => x.Stream.Type == Data.Streams.Stream.StreamType.Audio).Select(x => (AudioStream)x.Stream).ToList();

            if (ac == CodecUtils.AudioCodec.StripAudio || streams.Count == 0)
                return 0;

            int baseKbps = Program.mainForm.encAudQualUpDown.Text.GetInt();
            int overrideCh = Program.mainForm.encAudChannelsBox.Text.Split(' ')[0].GetInt();
            double total = 0;

            foreach (AudioStream s in streams)
            {
                int ch = overrideCh > 0 ? overrideCh : Math.Max(1, s.Channels);

                if (ac == CodecUtils.AudioCodec.CopyAudio)
                    total += s.Kbits > 0 ? s.Kbits : 192;
                else if (ac == CodecUtils.AudioCodec.Flac)
                    total += ch * Math.Max(44100, s.SampleRate) * 16 * 0.55 / 1000.0; // FLAC typically lands near 55% of PCM
                else
                    total += baseKbps * MiscUtils.GetAudioBitrateMultiplier(ch);
            }

            return total;
        }

        #endregion

        static string LastLine(string s) => (s ?? "").Trim().SplitIntoLines().LastOrDefault()?.Trim() ?? "unknown error";

        static void TryDelete(params string[] paths)
        {
            foreach (string p in paths)
                try { if (File.Exists(p)) File.Delete(p); } catch { }
        }

        public static void CleanWorkDir()
        {
            try { if (Directory.Exists(WorkDir)) Directory.Delete(WorkDir, true); } catch { }
        }
    }
}
