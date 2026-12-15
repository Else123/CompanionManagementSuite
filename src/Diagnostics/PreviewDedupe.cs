using System.Collections.Generic;
using CompanionSuite.Core;

namespace CompanionSuite.Diagnostics
{
    /// <summary>
    /// Per-key dedupe for Suggest previews: a preview is worth logging only when it differs from the
    /// last one seen for that key. An empty preview resets the key so a reappearing one is logged again.
    /// </summary>
    public sealed class PreviewDedupe
    {
        private readonly Dictionary<string, ChangeDetector> _byKey = new Dictionary<string, ChangeDetector>();

        /// <summary>Returns true when the preview is new or changed (and non-empty) and should be logged.</summary>
        public bool ShouldLog(string key, IReadOnlyList<string> preview)
        {
            if (!_byKey.TryGetValue(key, out ChangeDetector detector))
            {
                detector = new ChangeDetector();
                _byKey[key] = detector;
            }

            if (preview == null || preview.Count == 0)
            {
                detector.Update(string.Empty);
                return false;
            }

            return detector.Update(string.Join("|", preview));
        }
    }
}
