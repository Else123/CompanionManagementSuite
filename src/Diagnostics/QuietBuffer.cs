using System;
using System.Collections.Generic;

namespace CompanionSuite.Diagnostics
{
    /// <summary>Result of closing a quiet section.</summary>
    public enum QuietEnd
    {
        /// <summary>No section was open; nothing happened.</summary>
        NotOpen,

        /// <summary>An inner section closed; the outermost is still open.</summary>
        Nested,

        /// <summary>The outermost section closed and its lines went to the sink (or were never held back).</summary>
        Emitted,

        /// <summary>The outermost section closed with nothing worth keeping: its held lines were discarded.
        /// The caller replaces them with a skip line, so an unchanged pass is never fully silent.</summary>
        Dropped,
    }

    /// <summary>
    /// Engine-free core of the quiet log sections: holds back the lines of an automatic pass and
    /// only passes them to the sink when the pass changed something or hit a problem; otherwise End
    /// reports <see cref="QuietEnd.Dropped"/> so the caller can write a deduplicated skip line instead.
    /// Sections nest (inner ones join the outermost), an unbalanced End is ignored. Not thread-safe;
    /// the caller locks.
    /// </summary>
    public sealed class QuietBuffer
    {
        private readonly Action<string> _sink;
        private readonly List<string> _held = new List<string>();
        private int _depth;
        private bool _buffering;
        private bool _keep;

        public QuietBuffer(Action<string> sink)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        }

        /// <summary>Number of currently open sections.</summary>
        public int Depth
        {
            get { return _depth; }
        }

        /// <summary>True while lines are being held back.</summary>
        public bool IsBuffering
        {
            get { return _buffering; }
        }

        /// <summary>Opens a section. The outermost one starts buffering unless <paramref name="passThrough"/> (verbose) is set.</summary>
        public void Begin(bool passThrough)
        {
            if (_depth == 0)
            {
                _buffering = !passThrough;
                _keep = false;
                _held.Clear();
            }

            _depth++;
        }

        /// <summary>Writes a line: held back while buffering, otherwise straight to the sink.</summary>
        public void Write(string line)
        {
            if (_buffering)
            {
                _held.Add(line);
            }
            else
            {
                _sink(line);
            }
        }

        /// <summary>Marks the open section as worth emitting (a change, a Suggest preview, a warning).</summary>
        public void Keep()
        {
            _keep = true;
        }

        /// <summary>
        /// Emits everything held so far and stops holding back for the rest of the section. Used on
        /// errors so the lines leading up to the fault are never lost.
        /// </summary>
        public void Flush()
        {
            if (_buffering)
            {
                Emit();
                _buffering = false;
            }
        }

        /// <summary>
        /// Closes a section; returns <see cref="QuietEnd.NotOpen"/> (and does nothing) when none is open.
        /// When the outermost one closes, the held lines are emitted if <paramref name="changed"/> or kept,
        /// else dropped (<see cref="QuietEnd.Dropped"/>).
        /// </summary>
        public QuietEnd End(bool changed)
        {
            if (_depth == 0)
            {
                return QuietEnd.NotOpen;
            }

            if (changed)
            {
                _keep = true;
            }

            _depth--;
            if (_depth > 0)
            {
                return QuietEnd.Nested;
            }

            QuietEnd result = _buffering && !_keep ? QuietEnd.Dropped : QuietEnd.Emitted;
            if (_buffering && _keep)
            {
                Emit();
            }

            _held.Clear();
            _buffering = false;
            _keep = false;
            return result;
        }

        /// <summary>Emits held lines and resets, for log shutdown while a section is still open.</summary>
        public void Reset()
        {
            Flush();
            _held.Clear();
            _depth = 0;
            _keep = false;
        }

        private void Emit()
        {
            foreach (string line in _held)
            {
                _sink(line);
            }

            _held.Clear();
        }
    }

    /// <summary>
    /// Scope of one logged pass: always ends the section on Dispose (once), also when an exception
    /// propagates - then the pass counts as changed so the lines before the fault are kept.
    /// </summary>
    public sealed class PassScope : IDisposable
    {
        private readonly Action<bool, string> _end;

        // Defaults (changed, "aborted after error") cover an exception escaping the using block;
        // callers must call Complete or Fail on every normal path.
        private bool _changed = true;
        private string _summary = "aborted after error";
        private bool _disposed;

        public PassScope(Action<bool, string> end)
        {
            _end = end ?? throw new ArgumentNullException(nameof(end));
        }

        /// <summary>Normal completion: whether the pass changed things; the summary closes the block.</summary>
        public void Complete(bool changed, string summary)
        {
            _changed = changed;
            _summary = summary;
        }

        /// <summary>Completion after a handled fault: the block is kept and closed with the given summary.</summary>
        public void Fail(string summary)
        {
            _changed = true;
            _summary = summary;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            try
            {
                _end(_changed, _summary);
            }
            catch (Exception)
            {
                // Logging must never take the game down.
            }
        }
    }
}
