using Nmkoder.Extensions;
using Nmkoder.IO;
using Nmkoder.Main;
using Nmkoder.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using static Nmkoder.Media.AvProcess;

namespace Nmkoder.Media
{
    class Av1anOutputHandler
    {
        static int currentQueueSize;
        public static Task currentLogReaderTask;

        public static void LogOutput(string line, string logFilename, LogMode logMode, bool showProgressBar)
        {
            if (RunTask.canceled || string.IsNullOrWhiteSpace(line) || line.Length < 6)
                return;

            lastOutputAv1an = lastOutputAv1an + "\n" + line;

            bool hidden = logMode == LogMode.Hidden;

            if (HideMessage(line)) // Don't print certain warnings 
                hidden = true;

            bool replaceLastLine = logMode == LogMode.OnlyLastLine;

            Logger.Log(line, hidden, replaceLastLine, "av1an");

            if (line.Contains("Could not open file"))
            {
                RunTask.Cancel($"Error: {line}");
                return;
            }
        }

        /// <summary>
        /// Nmkoder 2: progress from av1an's temp folder (done.json + chunks.json). Both old (0.3) and current (0.5) av1an
        /// write these, unlike the log file, whose name and location changed between versions.
        /// </summary>
        public static async Task ParseProgressLoop(System.Diagnostics.Process proc)
        {
            string dir = AvProcess.lastTempDirAv1an;
            string doneFile = Path.Combine(dir, "done.json");
            string chunksFile = Path.Combine(dir, "chunks.json");
            NmkdStopwatch sw = new NmkdStopwatch();
            int totalChunks = 0;
            int startFrames = -1;
            string lastMsg = "";

            while (Program.busy && !RunTask.canceled && !HasExited(proc))
            {
                await Task.Delay(1000);

                try
                {
                    if (!File.Exists(doneFile))
                        continue;

                    if (totalChunks == 0 && File.Exists(chunksFile))
                    {
                        var chunks = Newtonsoft.Json.Linq.JToken.Parse(ReadShared(chunksFile));
                        totalChunks = chunks is Newtonsoft.Json.Linq.JArray arr ? arr.Count : 0;
                    }

                    var done = Newtonsoft.Json.Linq.JObject.Parse(ReadShared(doneFile));
                    long totalFrames = (long?)done["frames"] ?? 0;
                    var doneChunks = done["done"] as Newtonsoft.Json.Linq.JObject;
                    int chunksDone = doneChunks?.Count ?? 0;
                    long framesDone = 0, bytesDone = 0;

                    if (doneChunks != null)
                    {
                        foreach (var c in doneChunks.Properties())
                        {
                            framesDone += (long?)c.Value["frames"] ?? 0;
                            bytesDone += (long?)c.Value["size_bytes"] ?? 0;
                        }
                    }

                    if (startFrames < 0) startFrames = (int)framesDone; // resumed encodes: measure speed from here
                    if (totalFrames <= 0) continue;

                    int pct = FormatUtils.RatioInt(framesDone, totalFrames);
                    Program.mainForm.SetProgress(pct);

                    string eta = "";
                    double secs = sw.ElapsedMs / 1000.0;

                    if (framesDone - startFrames > 0 && secs > 20)
                    {
                        double fps = (framesDone - startFrames) / secs;
                        eta = $" · {fps:0.0} fps · ETA {FormatUtils.Time(TimeSpan.FromSeconds((totalFrames - framesDone) / fps), false)}";
                    }

                    string size = framesDone > 0 && bytesDone > 0 ? $" · projected size {FormatUtils.Bytes((long)((double)bytesDone / framesDone * totalFrames))}" : "";
                    string chunkStr = totalChunks > 0 ? $"{chunksDone}/{totalChunks} chunks" : $"{chunksDone} chunks";
                    string msg = $"AV1AN: {pct}% ({chunkStr}){eta}{size}";

                    if (msg != lastMsg)
                    {
                        Logger.Log(msg, false, Logger.LastUiLine.StartsWith("AV1AN: "));
                        lastMsg = msg;
                    }
                }
                catch (Exception e)
                {
                    Logger.Log($"av1an progress read failed (will retry): {e.Message}", true);
                }
            }
        }

        static bool HasExited(System.Diagnostics.Process p)
        {
            try { return p == null || p.HasExited; } catch { return true; }
        }

        static string ReadShared(string path)
        {
            using (var fs = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sr = new StreamReader(fs))
                return sr.ReadToEnd();
        }

        static bool HideMessage(string msg)
        {
            string[] hiddenMsgs = new string[] { };

            foreach (string str in hiddenMsgs)
                if (msg.MatchesWildcard($"*{str}*"))
                    return true;

            return false;
        }
    }
}
