using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using VFXBefore.Core;

namespace VFXBefore
{
    internal sealed class Encoder : IDisposable
    {
        private readonly Process process;
        private readonly StringBuilder errors = new StringBuilder();

        public Encoder(string ffmpeg, int width, int height, int fps, string partPath, double usageLimit)
        {
            var args = Ffmpeg.EncodeArguments(width, height, fps, partPath,
                UsageBudget.EncoderThreads(Environment.ProcessorCount, usageLimit), true);
            process = new Process
            {
                StartInfo = new ProcessStartInfo(ffmpeg, Ffmpeg.Join(args))
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardError = true
                }
            };
            // 必须持续读取错误输出，否则管道写满后两边互相等待
            process.ErrorDataReceived += (s, e) =>
            {
                lock (errors) { if (e.Data != null && errors.Length < 4000) errors.AppendLine(e.Data); }
            };
            process.Start();
            process.BeginErrorReadLine();
        }

        public bool HasExited => process.HasExited;

        public string Errors
        {
            get { lock (errors) return errors.ToString(); }
        }

        public void Write(byte[] frame)
        {
            try { process.StandardInput.BaseStream.Write(frame, 0, frame.Length); }
            catch (IOException) { throw new InvalidOperationException("FFmpeg 中途退出：" + Errors); }
        }

        public void Finish() => process.StandardInput.Close();

        public int ExitCode => process.ExitCode;

        public void Dispose()
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                    process.WaitForExit(3000);
                }
            }
            catch (InvalidOperationException) { }
            process.Dispose();
        }

        /// <summary>依次查找设置里的路径、模组文件夹、系统 PATH。</summary>
        public static string Locate()
        {
            string name = Path.DirectorySeparatorChar == '\\' ? "ffmpeg.exe" : "ffmpeg";
            string configured = (Main.Settings.FfmpegPath ?? "").Trim().Trim('"');
            if (configured.Length > 0)
                return File.Exists(configured) ? configured : throw new FileNotFoundException("设置里的 FFmpeg 路径不存在");

            string local = Path.Combine(Main.Mod.Path, name);
            if (File.Exists(local)) return local;

            foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                try
                {
                    string candidate = Path.Combine(dir.Trim().Trim('"'), name);
                    if (dir.Length > 0 && File.Exists(candidate)) return candidate;
                }
                catch (ArgumentException) { /* PATH 里的非法项跳过 */ }
            }
            throw new FileNotFoundException(
                "找不到 FFmpeg。请把 " + name + " 放进 " + Main.Mod.Path + "，或在模组设置里填写路径");
        }
    }
}
