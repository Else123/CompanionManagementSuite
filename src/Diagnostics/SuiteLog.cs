using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace CompanionSuite.Diagnostics
{
    /// <summary>
    /// Writes a detailed play-session trace to a file so a playtest can be reviewed afterwards instead
    /// of being narrated live. Every decision the suite makes - and every item that moves - is recorded
    /// with enough context to tell "worked as intended" apart from "looked fine but was wrong".
    ///
    /// The file stays open with shared read access and flushes on every line, so it can be tailed while
    /// the game runs and survives a crash mid-pass.
    /// </summary>
    public static class SuiteLog
    {
        private const string FileName = "companion-suite.log";
        private const string PreviousFileName = "companion-suite.prev.log";

        // Main-thread use is assumed: the quiet buffer and indent are global, not per thread.
        private static readonly object Gate = new object();
        private static StreamWriter _writer;
        private static int _indent;
        private static readonly QuietBuffer Quiet = new QuietBuffer(WriteToFile);

        public static string LogPath { get; private set; }

        /// <summary>
        /// Verbose tracing (per-candidate tables, rejected alternatives). OFF by default so the log
        /// stays readable; the MCM "Verbose log" setting turns it on when a decision needs tracing.
        /// </summary>
        public static bool Verbose { get; set; }

        public static bool IsEnabled
        {
            get { return _writer != null; }
        }

        /// <summary>
        /// Open the log for this game session, rotating the previous run's file aside so the newest
        /// session is always the one in companion-suite.log.
        /// </summary>
        public static void Start(string moduleVersion)
        {
            lock (Gate)
            {
                if (_writer != null)
                {
                    return;
                }

                try
                {
                    string directory = ResolveDirectory();
                    Directory.CreateDirectory(directory);

                    string path = Path.Combine(directory, FileName);
                    RotatePrevious(directory, path);

                    var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
                    _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
                    LogPath = path;
                    _indent = 0;
                    Quiet.Reset();

                    WriteRaw("========================================================================");
                    WriteRaw("Companion Management Suite - session log");
                    WriteRaw("Module version : " + moduleVersion);
                            WriteRaw("Started        : " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                    WriteRaw("Log file       : " + path);
                    WriteRaw("========================================================================");
                }
                catch (Exception)
                {
                    // Logging must never take the game down; if the file cannot be opened we stay silent.
                    _writer = null;
                    LogPath = null;
                }
            }
        }

        public static void Stop()
        {
            lock (Gate)
            {
                if (_writer == null)
                {
                    return;
                }

                try
                {
                    Quiet.Reset();
                    WriteRaw("--- log closed " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ---");
                    _writer.Dispose();
                }
                catch (Exception)
                {
                    // Nothing useful to do while shutting down.
                }
                finally
                {
                    _writer = null;
                }
            }
        }

        /// <summary>A titled block, e.g. one equip pass. Everything until <see cref="EndSection"/> is indented.</summary>
        public static void Section(string title)
        {
            lock (Gate)
            {
                if (_writer == null)
                {
                    return;
                }

                WriteRaw(string.Empty);
                WriteRaw("[" + Timestamp() + "] === " + title + " ===");
                _indent++;
            }
        }

        /// <summary>
        /// A section for an automatic pass that usually does nothing: everything written until the
        /// returned scope is disposed is held back and only emitted if the pass was marked changed,
        /// logged a warning or error, or Verbose is on. With <paramref name="quiet"/> false it is a
        /// plain <see cref="Section"/>. Sections nest; inner ones join the outermost.
        /// </summary>
        public static PassScope Pass(string title, bool quiet)
        {
            if (quiet)
            {
                BeginQuietSection(title);
                return new PassScope(EndQuietSection);
            }

            Section(title);
            return new PassScope((changed, summary) => EndSection(summary));
        }

        /// <summary>Forces the open quiet section to be emitted, e.g. for Suggest previews that must reach the player.</summary>
        public static void Keep()
        {
            lock (Gate)
            {
                Quiet.Keep();
            }
        }

        private static void BeginQuietSection(string title)
        {
            lock (Gate)
            {
                Quiet.Begin(Verbose);
                Section(title);
            }
        }

        private static void EndQuietSection(bool changed, string summary)
        {
            lock (Gate)
            {
                if (Quiet.Depth == 0)
                {
                    return; // unbalanced End: ignore, leave indentation alone
                }

                EndSection(summary);
                Quiet.End(changed);
            }
        }

        public static void EndSection(string summary = null)
        {
            lock (Gate)
            {
                if (_writer == null)
                {
                    return;
                }

                if (!string.IsNullOrEmpty(summary))
                {
                    Write("-> " + summary);
                }

                if (_indent > 0)
                {
                    _indent--;
                }
            }
        }

        public static void Line(string text)
        {
            lock (Gate)
            {
                Write(text);
            }
        }

        public static void Kv(string key, object value)
        {
            lock (Gate)
            {
                Write(key.PadRight(22) + ": " + (value ?? "(null)"));
            }
        }

        /// <summary>A nested detail line, one level deeper than the current block.</summary>
        public static void Detail(string text)
        {
            lock (Gate)
            {
                _indent++;
                Write(text);
                _indent--;
            }
        }

        /// <summary>A nested detail line that is only written when <see cref="Verbose"/> is on.</summary>
        public static void Trace(string text)
        {
            if (!Verbose)
            {
                return;
            }

            Detail(text);
        }

        public static void Warn(string text)
        {
            lock (Gate)
            {
                Quiet.Keep();
                Write("WARN  " + text);
            }
        }

        /// <summary>
        /// Record an exception with its context. Callers wrap their passes so a fault shows up here
        /// rather than as an unexplained crash during play.
        /// </summary>
        public static void Error(string context, Exception ex)
        {
            lock (Gate)
            {
                Quiet.Keep();
                Quiet.Flush(); // crash context: the lines before the fault go out with it
                Write("ERROR " + context + ": " + (ex != null ? ex.GetType().Name + " - " + ex.Message : "(no exception)"));
                if (ex != null && ex.StackTrace != null)
                {
                    _indent++;
                    foreach (string line in ex.StackTrace.Split('\n'))
                    {
                        Write(line.TrimEnd());
                    }

                    _indent--;
                }
            }
        }

        private static void Write(string text)
        {
            if (_writer == null)
            {
                return;
            }

            WriteRaw(new string(' ', _indent * 2) + text);
        }

        private static void WriteRaw(string text)
        {
            Quiet.Write(text);
        }

        private static void WriteToFile(string text)
        {
            if (_writer == null)
            {
                return;
            }

            try
            {
                _writer.WriteLine(text);
            }
            catch (Exception)
            {
                // A failing log write must not disturb the game.
            }
        }

        private static string Timestamp()
        {
            return DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        }

        private static void RotatePrevious(string directory, string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return;
                }

                string previous = Path.Combine(directory, PreviousFileName);
                if (File.Exists(previous))
                {
                    File.Delete(previous);
                }

                File.Move(path, previous);
            }
            catch (Exception)
            {
                // If rotation fails the new file simply overwrites the old one.
            }
        }

        /// <summary>
        /// Prefer the game's own user folder under Documents so the log sits where a player would look
        /// for it; fall back to Documents itself if that folder is not present.
        /// </summary>
        private static string ResolveDirectory()
        {
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string gameFolder = Path.Combine(documents, "Mount and Blade II Bannerlord");
            string baseFolder = Directory.Exists(gameFolder) ? gameFolder : documents;
            return Path.Combine(baseFolder, "CompanionManagementSuite");
        }
    }
}
