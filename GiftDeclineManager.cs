using System.Collections.Generic;
using StardewModdingAPI;
using StardewValley;

namespace AllinOneFriendship
{
    /// <summary>
    /// Manages the gift taste drift system (GiftDecline parity).
    /// Offsets are stored in SMAPI's per-save data API so they persist
    /// across sessions without touching the save file directly.
    /// Key: "npcName|itemId"  Value: number of steps the taste has drifted down
    /// </summary>
    internal class GiftDeclineManager
    {
        private readonly IDataHelper _dataApi;
        private readonly IMonitor _monitor;
        private const string DataKey = "AllinOneFriendship.GiftCounts";

        // npcName → itemId → {count, offset}
        private Dictionary<string, Dictionary<string, GiftRecord>> _data = new();

        internal GiftDeclineManager(IDataHelper dataApi, IMonitor monitor)
        {
            _dataApi = dataApi;
            _monitor = monitor;
        }

        // ── Persistence ───────────────────────────────────────────────────────

        internal void Load()
        {
            // Farmhands don't have local access to the save file; only the host may read/write it.
            if (!Context.IsMainPlayer)
            {
                _data = new Dictionary<string, Dictionary<string, GiftRecord>>();
                return;
            }

            _data = _dataApi.ReadSaveData<Dictionary<string, Dictionary<string, GiftRecord>>>(DataKey)
                    ?? new Dictionary<string, Dictionary<string, GiftRecord>>();
        }

        internal void Save()
        {
            if (!Context.IsMainPlayer)
                return;

            _dataApi.WriteSaveData(DataKey, _data);
        }

        // ── Public API ────────────────────────────────────────────────────────

        /// <summary>
        /// Called each time a gift is given. Records the count, and if it
        /// exceeds the threshold, increments the offset (up to MaxDeviation).
        /// Returns the current offset for the caller to apply.
        /// </summary>
        internal int RecordGift(string npcName, string itemId, ModConfig cfg)
        {
            if (!cfg.EnableGiftDecline) return 0;

            if (!_data.ContainsKey(npcName))
                _data[npcName] = new Dictionary<string, GiftRecord>();

            if (!_data[npcName].ContainsKey(itemId))
                _data[npcName][itemId] = new GiftRecord();

            var rec = _data[npcName][itemId];
            rec.Count++;

            if (rec.Count >= cfg.GiftDeclineReduceAfterGifts
                && rec.Offset < cfg.GiftDeclineMaxDeviation)
            {
                rec.Offset++;
                _monitor.Log(
                    $"[GiftDecline] {npcName}'s taste for item {itemId} drifted " +
                    $"(offset now {rec.Offset}).", LogLevel.Debug);
            }

            return rec.Offset;
        }

        /// <summary>Returns the current taste offset for an NPC/item pair (0 = no drift).</summary>
        internal int GetOffset(string npcName, string itemId)
        {
            if (_data.TryGetValue(npcName, out var items) &&
                items.TryGetValue(itemId, out var rec))
                return rec.Offset;
            return 0;
        }

        /// <summary>Resets all gift taste data (triggered by ResetEveryXDays).</summary>
        internal void ResetAll()
        {
            _data.Clear();
            _monitor.Log("[GiftDecline] All gift taste offsets have been reset.", LogLevel.Info);
        }

        // ── Data model ────────────────────────────────────────────────────────

        private class GiftRecord
        {
            public int Count { get; set; }
            public int Offset { get; set; }
        }
    }
}
