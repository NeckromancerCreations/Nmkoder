using Nmkoder.IO;
using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace Nmkoder.Data
{
    /// <summary> Version info for the bundled ffmpeg.exe, used to pick syntax that works on both old and new builds. </summary>
    static class FfmpegInfo
    {
        static int? major;

        /// <summary> Major version of bin\ffmpeg.exe (e.g. 4 or 9). Git/master builds count as very new. Returns 0 if unknown. </summary>
        public static int MajorVersion
        {
            get
            {
                if (major.HasValue)
                    return major.Value;

                major = 0;

                try
                {
                    string exe = Path.Combine(Paths.GetBinPath(), "ffmpeg.exe");
                    var psi = new ProcessStartInfo(exe, "-hide_banner -version") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };

                    using (Process p = Process.Start(psi))
                    {
                        string first = p.StandardOutput.ReadLine() ?? "";
                        p.WaitForExit(5000);
                        Match m = Regex.Match(first, @"version n?(\d+)\.");
                        if (m.Success) major = int.Parse(m.Groups[1].Value);
                        else if (first.Contains("version N-") || first.Contains("-git")) major = 99;
                        Logger.Log($"FFmpeg: {first}", true);
                    }
                }
                catch (Exception e)
                {
                    Logger.Log($"Could not read FFmpeg version: {e.Message}", true);
                }

                return major.Value;
            }
        }

        /// <summary> Global "-vsync 1" for old builds only. Newer FFmpeg removed -vsync; its replacement (-fps_mode) is a
        /// per output option that has no effect on the stream copy concat this is used for, so it is simply omitted. </summary>
        public static string LegacyVsyncArg => MajorVersion > 0 && MajorVersion < 5 ? "-vsync 1" : "";
    }
}
