using System;
using System.Collections.Generic;
using StardewModdingAPI;
using StardewValley;

namespace AllinOneFriendship
{
    /// <summary>
    /// Grants passive friendship points to NPCs the player spends time near.
    ///
    /// Logic (mirrors the original PassiveFriendship mod, improved):
    ///   • Every 10 in-game minutes (TimeChanged) the player's surroundings are scanned.
    ///   • After the configured number of ticks, friendship is awarded to eligible NPCs.
    ///   • When ProximityRequireConsecutive is true the NPC must have been nearby in the
    ///     previous scan as well — one-time walk-bys don't count.
    ///   • Gains are scaled by category + per-NPC multipliers and capped by GetFriendshipCap.
    /// </summary>
    internal static class ProximityManager
    {
        // NPCs detected in the previous and current 10-minute scan windows.
        private static readonly HashSet<string> _nearbyPrev = new();
        private static readonly HashSet<string> _nearbyCurr = new();

        // How many TimeChanged ticks have accumulated since the last award.
        private static int _ticksAccumulated = 0;

        // ── Public API ────────────────────────────────────────────────────────

        /// <summary>Call on every GameLoop.TimeChanged (fires every 10 in-game minutes).</summary>
        internal static void OnTimeChanged()
        {
            if (!Context.IsWorldReady) return;
            var cfg = ModEntry.Config;
            if (!cfg.EnableProximityFriendship) return;

            Farmer farmer = Game1.player;
            var location  = farmer.currentLocation;
            if (location == null) return;

            // ── Rotate scan windows ───────────────────────────────────────────
            _nearbyPrev.Clear();
            foreach (string name in _nearbyCurr)
                _nearbyPrev.Add(name);
            _nearbyCurr.Clear();

            // ── Scan nearby NPCs (square / Chebyshev distance) ────────────────
            int radius     = cfg.ProximityRadius;
            int playerTileX = (int)farmer.Tile.X;
            int playerTileY = (int)farmer.Tile.Y;

            foreach (var character in location.characters)
            {
                if (character is not NPC npc) continue;
                if (!npc.CanSocialize) continue;
                if (!farmer.friendshipData.ContainsKey(npc.Name)) continue;

                int dx = Math.Abs((int)npc.Tile.X - playerTileX);
                int dy = Math.Abs((int)npc.Tile.Y - playerTileY);
                if (dx <= radius && dy <= radius)
                    _nearbyCurr.Add(npc.Name);
            }

            // ── Wait for the configured number of ticks before awarding ───────
            _ticksAccumulated++;
            if (_ticksAccumulated < cfg.ProximityIntervalTicks) return;
            _ticksAccumulated = 0;

            // ── Award friendship to eligible NPCs ─────────────────────────────
            foreach (var character in location.characters)
            {
                if (character is not NPC npc) continue;
                if (!_nearbyCurr.Contains(npc.Name)) continue;
                if (cfg.ProximityRequireConsecutive && !_nearbyPrev.Contains(npc.Name)) continue;
                if (!farmer.friendshipData.TryGetValue(npc.Name, out var fd)) continue;

                int cap = FriendshipHelper.GetFriendshipCap(npc, farmer, cfg);
                if (fd.Points >= cap) continue;

                float mult   = FriendshipHelper.GetGainMultiplier(npc, farmer, cfg);
                int   points = (int)(cfg.ProximityPointsPerInterval * mult);
                if (points <= 0) continue;

                FriendshipHelper.ApplyFriendship(points, npc, farmer, "proximity",
                    immediateEvent: true, bypassGameMultipliers: true);
            }
        }

        /// <summary>
        /// Reset all tracking state. Call on day start and when the player warps
        /// so stale "nearby" state from another location doesn't carry over.
        /// </summary>
        internal static void Clear()
        {
            _nearbyPrev.Clear();
            _nearbyCurr.Clear();
            _ticksAccumulated = 0;
        }
    }
}
