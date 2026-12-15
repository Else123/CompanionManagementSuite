using System;
using System.Collections.Generic;

namespace CompanionSuite.Diagnostics
{
    /// <summary>What happened to one unit of work (usually one hero's pass) of a feature.</summary>
    public enum ProofOutcome
    {
        Changed,
        Skipped,
        Failed,
    }

    /// <summary>
    /// Per-feature outcome counters for the daily summary line. Features with no counts since the last
    /// flush are not listed. Not thread-safe; the caller locks.
    /// </summary>
    public sealed class ProofCounters
    {
        private readonly SortedDictionary<string, int[]> _byFeature =
            new SortedDictionary<string, int[]>(StringComparer.Ordinal);

        public void Count(string feature, ProofOutcome outcome)
        {
            if (string.IsNullOrEmpty(feature))
            {
                return;
            }

            if (!_byFeature.TryGetValue(feature, out int[] counts))
            {
                counts = new int[3];
                _byFeature[feature] = counts;
            }

            counts[(int)outcome]++;
        }

        /// <summary>One formatted line per feature that has counts (sorted by feature), then resets all counters.</summary>
        public List<string> Flush(string scope)
        {
            var lines = new List<string>();
            foreach (KeyValuePair<string, int[]> entry in _byFeature)
            {
                lines.Add(ProofFormat.Summary(scope, entry.Key,
                    entry.Value[(int)ProofOutcome.Changed],
                    entry.Value[(int)ProofOutcome.Skipped],
                    entry.Value[(int)ProofOutcome.Failed]));
            }

            _byFeature.Clear();
            return lines;
        }
    }
}
