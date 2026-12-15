using System;
using System.IO;
using System.Text;

namespace CompanionSuite.Diagnostics
{
    /// <summary>
    /// Append-only log file with a size cap: when the next line would push the file past the cap, the
    /// file is moved to the previous-file path (replacing an older one) and a fresh file is started.
    /// The size is tracked as bytes written, so no file system call is needed per line. The file is
    /// shared for reading and flushed on every line, so it can be tailed while the game runs.
    /// Not thread-safe; the caller locks.
    /// </summary>
    public sealed class RollingLogFile : IDisposable
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        private readonly string _path;
        private readonly string _previousPath;
        private readonly long _maxBytes;
        private const int MaxFallbacks = 5;
        private StreamWriter _writer;
        private long _bytes;
        private bool _disposed;
        private string _pendingNote;

        public RollingLogFile(string path, string previousPath, long maxBytes)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException("path required", nameof(path));
            }

            if (maxBytes <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxBytes));
            }

            _path = path;
            _previousPath = previousPath;
            _maxBytes = maxBytes;
            Open();
        }

        /// <summary>Bytes written to the current file (since it was created or last rolled).</summary>
        public long BytesWritten
        {
            get { return _bytes; }
        }

        /// <summary>How many times the file rolled over to the previous-file path.</summary>
        public int Rolls { get; private set; }

        public void WriteLine(string text)
        {
            if (_disposed)
            {
                return;
            }

            if (_writer == null && !Reopen())
            {
                return;
            }

            long size = Utf8.GetByteCount(text) + Environment.NewLine.Length;
            if (_bytes > 0 && _bytes + size > _maxBytes)
            {
                Roll();
                if (_writer == null)
                {
                    return;
                }
            }

            _writer.WriteLine(text);
            _bytes += size;
        }

        public void Dispose()
        {
            _disposed = true;
            CloseWriter();
        }

        private void CloseWriter()
        {
            if (_writer != null)
            {
                _writer.Dispose();
                _writer = null;
            }
        }

        private void Open()
        {
            OpenAt(_path);
        }

        private void OpenAt(string path)
        {
            var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
            _writer = new StreamWriter(stream, Utf8) { AutoFlush = true };
            _bytes = 0;
        }

        private void Roll()
        {
            CloseWriter();
            bool moved = false;
            try
            {
                if (!string.IsNullOrEmpty(_previousPath))
                {
                    if (File.Exists(_previousPath))
                    {
                        File.Delete(_previousPath);
                    }

                    File.Move(_path, _previousPath);
                    moved = true;
                }
            }
            catch (Exception)
            {
                // A reader may hold the file open without delete sharing: the new file then simply
                // truncates the old one, which still keeps the size bounded.
            }

            _pendingNote = moved
                ? "--- log rolled at the size cap; the earlier part is in " + Path.GetFileName(_previousPath) + " ---"
                : "--- log truncated at the size cap (could not move to "
                    + (string.IsNullOrEmpty(_previousPath) ? "a previous file" : Path.GetFileName(_previousPath)) + ") ---";
            Rolls++;
            Reopen();
        }

        /// <summary>
        /// Opens the log again after a roll (or after an earlier failed attempt). If the log path itself cannot
        /// be opened, falls back to "name.N.log" next to it, so the session is not silently left without a log.
        /// </summary>
        private bool Reopen()
        {
            string target = _path;
            for (int attempt = 0; attempt <= MaxFallbacks; attempt++)
            {
                try
                {
                    OpenAt(target);
                    WritePendingNote();
                    return true;
                }
                catch (Exception)
                {
                    target = Path.Combine(
                        Path.GetDirectoryName(_path) ?? string.Empty,
                        Path.GetFileNameWithoutExtension(_path) + "." + (attempt + 1) + Path.GetExtension(_path));
                }
            }

            _writer = null; // retried on the next write
            return false;
        }

        private void WritePendingNote()
        {
            if (_pendingNote == null)
            {
                return;
            }

            _writer.WriteLine(_pendingNote);
            _bytes += Utf8.GetByteCount(_pendingNote) + Environment.NewLine.Length;
            _pendingNote = null;
        }
    }
}
