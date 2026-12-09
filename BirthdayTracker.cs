using System.Collections.Generic;
using StardewModdingAPI;
using StardewValley;

namespace AllinOneFriendship
{
    /// <summary>
    /// Tracks whether the player actually gave a birthday gift to each NPC this year.
    /// Stored in SMAPI per-save data so it survives reloads without touching the save file.
    ///
    /// Key format: "year_season_npcName"  e.g. "3_spring_Emily"
    /// Value: true if a birthday gift was received this birthday.
    /// </summary>
    internal class BirthdayTracker
    {
        private readonly IDataHelper _data;
        private const string DataKey = "AllinOneFriendship.BirthdayGiftsReceived";

        // year_season_npcName → gifted?
        private Dictionary<string, bool> _flags = new();

        internal BirthdayTracker(IDataHelper data) => _data = data;

        // ── Lifecycle ─────────────────────────────────────────────────────────

        internal void Load()
        {
            // Farmhands don't have local access to the save file; only the host may read/write it.
            if (!Context.IsMainPlayer)
            {
                _flags = new Dictionary<string, bool>();
                return;
            }

            _flags = _data.ReadSaveData<Dictionary<string, bool>>(DataKey)
                     ?? new Dictionary<string, bool>();
        }

        internal void Save()
        {
            if (!Context.IsMainPlayer)
                return;

            _data.WriteSaveData(DataKey, _flags);
        }

        // ── API ───────────────────────────────────────────────────────────────

        /// <summary>Called from the gift patch when a birthday gift is given.</summary>
        internal void RecordBirthdayGift(string npcName)
        {
            string key = MakeKey(npcName);
            _flags[key] = true;
        }

        /// <summary>
        /// Returns true if the player gave a birthday gift to this NPC this year.
        /// Used by DecayManager to decide whether to apply the missed-birthday penalty.
        /// </summary>
        internal bool DidReceiveBirthdayGift(string npcName)
        {
            return _flags.TryGetValue(MakeKey(npcName), out bool val) && val;
        }

        // ── Private ───────────────────────────────────────────────────────────

        private static string MakeKey(string npcName)
            => $"{Game1.year}_{Game1.currentSeason}_{npcName}";
    }
}
