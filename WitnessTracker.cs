using System.Collections.Generic;

namespace AllinOneFriendship
{
    /// <summary>
    /// Tracks how many times each NPC has witnessed a player interaction today.
    /// Used to implement the exponential stacking mode (bonus applies every 2^n times).
    /// Cleared each morning in ModEntry.OnDayStarted.
    /// </summary>
    internal class WitnessTracker
    {
        // witnessName → count of interactions witnessed today
        private readonly Dictionary<string, int> _counts = new();

        internal void Clear() => _counts.Clear();

        /// <summary>
        /// Increments the witness count for the NPC and returns whether a bonus
        /// should be granted this time.
        ///
        /// Non-stacking mode: always grant (returns true).
        /// Stacking mode: grant only on interaction counts that are powers of 2
        ///   (1st, 2nd, 4th, 8th, 16th…) so bonus becomes rarer as it accumulates.
        /// </summary>
        internal bool RecordAndCheck(string witnessName, bool stackExponentially)
        {
            if (!_counts.ContainsKey(witnessName))
                _counts[witnessName] = 0;

            _counts[witnessName]++;
            int count = _counts[witnessName];

            if (!stackExponentially) return true;

            // Grant when count is a power of 2 (1, 2, 4, 8, …)
            return count > 0 && (count & (count - 1)) == 0;
        }
    }
}
