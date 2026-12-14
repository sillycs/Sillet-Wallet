// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Sillet.Net;

namespace Sillet.App.Services
{
    public sealed class PluginProcess
    {
        private const int MaxLineLength = 512 * 1024;
        private readonly AddonManifest manifest;
        private readonly object gate = new object();
        private Process process;
        private StreamWriter input;

        public PluginProcess(AddonManifest manifest)
        {
            this.manifest = manifest;
        }

        public event Action<JsonValue> Received;
        public event Action<string> Stopped;

        public bool IsRunning
        {
            get
            {
                try
                {
                    return process != null && !process.HasExited;
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            }
        }

        public string Start()
        {
            if (IsRunning) return null;
            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = manifest.ProgramCommand,
                    WorkingDirectory = manifest.Directory,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = new UTF8Encoding(false),
                    StandardErrorEncoding = new UTF8Encoding(false),
                    Arguments = string.Join(" ", manifest.ProgramArgs.Select(QuoteArgument)),
                };
                info.EnvironmentVariables["SILLET_PLUGIN_ID"] = manifest.Id;
                info.EnvironmentVariables["SILLET_PLUGIN_API"] = "1";
                var started = Process.Start(info);
                if (started == null) return "Could not start";
                input = new StreamWriter(started.StandardInput.BaseStream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
                process = started;
                var reader = Task.Run(() => ReadLoop(started));
                var errors = Task.Run(() => DrainErrors(started));
                return null;
            }
            catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException || ex is IOException || ex is PlatformNotSupportedException || ex is ArgumentException)
            {
                return ex.Message;
            }
        }

        public bool Send(object message)
        {
            var target = process;
            if (target == null) return false;
            try
            {
                var line = Json.Serialize(message);
                lock (gate)
                {
                    var writer = input;
                    if (writer == null) return false;
                    writer.WriteLine(line);
                    writer.Flush();
                }
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is ObjectDisposedException)
            {
                return false;
            }
        }

        public void Stop()
        {
            var target = process;
            process = null;
            if (target == null) return;
            try
            {
                lock (gate)
                {
                    var writer = input;
                    if (writer != null)
                    {
                        writer.WriteLine("{\"type\":\"stop\"}");
                        writer.Flush();
                    }
                    input = null;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is ObjectDisposedException)
            {
            }
            var ignored = Task.Run(async () =>
            {
                await Task.Delay(1500);
                try
                {
                    if (!target.HasExited) target.Kill();
                }
                catch (Exception ex) when (ex is InvalidOperationException || ex is Win32Exception || ex is NotSupportedException)
                {
                }
                target.Dispose();
            });
        }

        private void ReadLoop(Process target)
        {
            try
            {
                string line;
                while ((line = target.StandardOutput.ReadLine()) != null)
                {
                    if (line.Length == 0 || line.Length > MaxLineLength) continue;
                    JsonValue message;
                    try
                    {
                        message = JsonValue.Parse(line);
                    }
                    catch (FormatException)
                    {
                        continue;
                    }
                    if (message == null || !message.IsObject) continue;
                    var handler = Received;
                    if (handler != null && ReferenceEquals(process, target)) handler(message);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is ObjectDisposedException)
            {
            }
            if (ReferenceEquals(process, target))
            {
                process = null;
                var stopped = Stopped;
                if (stopped != null) stopped(lastError);
            }
        }

        private string lastError = "";

        private static string QuoteArgument(string value)
        {
            if (string.IsNullOrEmpty(value)) return "\"\"";
            if (value.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return value;
            var builder = new StringBuilder("\"");
            var slashes = 0;
            foreach (var letter in value)
            {
                if (letter == '\\')
                {
                    slashes++;
                    continue;
                }
                if (letter == '"')
                {
                    builder.Append('\\', slashes * 2 + 1);
                    builder.Append('"');
                }
                else
                {
                    builder.Append('\\', slashes);
                    builder.Append(letter);
                }
                slashes = 0;
            }
            builder.Append('\\', slashes * 2);
            builder.Append('"');
            return builder.ToString();
        }

        private void DrainErrors(Process target)
        {
            try
            {
                string line;
                while ((line = target.StandardError.ReadLine()) != null)
                    if (line.Trim().Length > 0) lastError = line.Length > 160 ? line.Substring(0, 160) : line;
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is ObjectDisposedException)
            {
            }
        }
    }
}
