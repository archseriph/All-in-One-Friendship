using System;
using System.Collections.Generic;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;

namespace AllinOneFriendship
{
    /// <summary>
    /// Handles ALL overnight friendship changes.
    ///
    /// Called from ModEntry.OnDayEnding (fires just before the player sleeps,
    /// while the day's data is still intact).
    ///
    /// Vanilla decay has NOT yet run when DayEnding fires — it runs during the
    /// sleep transition. We therefore DEFER our decay correction to OnDayStarted,
    /// once vanilla has already subtracted its amounts, and then fix up the delta.
    ///
    /// Weekly checks and event-based penalties are applied in DayEnding while we
    /// still know what happened today.
    /// </summary>
    internal static class DecayManager
    {
        private static ModConfig Config  => ModEntry.Config;
        private static IMonitor  Monitor => ModEntry.SMonitor;

        // Tracks which NPCs each farmer talked to at least once this week.
        // Key = farmerUniqueId, Value = set of npcNames talked to.
        // Reset every Monday (day 1 of each week cycle, i.e. day after Sunday check).
        private static readonly Dictionary<long, HashSet<string>> _weeklyTalkLog = new();

        // NPCs each farmer talked to (or gifted — gifting also sets TalkedToToday via the
        // same checkAction flow) on the day just ending. Snapshotted in OnDayEnding, while
        // TalkedToToday is still intact, because vanilla resets that flag as part of its own
        // overnight decay pass — by the time FixDecayOnDayStart runs the next morning, the
        // flag itself no longer tells us anything about yesterday.
        // Key = farmerUniqueId, Value = set of npcNames interacted with that day.
        private static readonly Dictionary<long, HashSet<string>> _talkedToYesterday = new();

        // Quest-fail snapshot: farmerId → (questId → (npcName, friendshipReward)).
        // Taken at OnDayEnding; compared at OnDayStarted. Quests absent in the morning
        // that were present at night failed overnight → friendship penalty applied.
        private static readonly Dictionary<long, Dictionary<int, (string npcName, int friendshipReward)>> _questSnapshot = new();

        // ─────────────────────────────────────────────────────────────────────
        //  PUBLIC ENTRY POINTS
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Called from ModEntry.OnDayStarted — AFTER vanilla decay has already run.
        /// We fix up the decay delta to match our configured value.
        /// </summary>
        internal static void FixDecayOnDayStart()
        {
            if (!Context.IsWorldReady) return;

            foreach (var farmer in Game1.getAllFarmers())
            {
                if (farmer?.friendshipData == null) continue;

                _talkedToYesterday.TryGetValue(farmer.UniqueMultiplayerID, out var talkedYesterday);

                foreach (var pair in farmer.friendshipData.Pairs)
                {
                    string npcName    = pair.Key;
                    NPC?   npc        = Game1.getCharacterFromName(npcName);
                    if (npc == null) continue;

                    // Vanilla skips decay entirely for any NPC talked to (or gifted) the
                    // previous day — nothing was actually subtracted, so there's nothing
                    // for us to correct or restore here.
                    if (talkedYesterday != null && talkedYesterday.Contains(npcName))
                        continue;

                    bool atCap = IsAtFriendshipCap(farmer, npc);
                    int vanillaDecay = GetVanillaDecay(farmer, npc, atCap);

                    if (Config.DisableAllDecay)
                    {
                        // Undo vanilla decay entirely
                        if (vanillaDecay < 0)
                            FriendshipHelper.ApplyFriendship(-vanillaDecay, npc, farmer, "decay disabled (restore)");
                        continue;
                    }

                    // Should decay happen at all?
                    bool shouldDecay = ShouldApplyDecay(farmer, npc, atCap);

                    if (!shouldDecay)
                    {
                        // Vanilla may have still decayed (if cap logic differs) — undo it
                        if (vanillaDecay < 0)
                            FriendshipHelper.ApplyFriendship(-vanillaDecay, npc, farmer, "decay stopped (restore)");
                        continue;
                    }

                    // Compute desired decay and compare to what vanilla applied
                    float mult         = FriendshipHelper.GetLossMultiplier(npc, farmer, Config);
                    int   desiredDecay = (int)(Config.DecayPerDay * mult); // positive = amount to lose
                    int   vanDecay     = -vanillaDecay; // convert to positive

                    // adjustment: positive means we want LESS decay than vanilla applied
                    int adjustment = vanDecay - desiredDecay;
                    // logAmount = the actual decay target (negative = friendship lost)
                    FriendshipHelper.ApplyFriendship(adjustment, npc, farmer, "daily decay", logAmount: -desiredDecay);
                }
            }
        }

        /// <summary>
        /// Determines whether decay should be applied to a given NPC based on all config toggles.
        /// </summary>
        /// <summary>
        /// Gate for every passive/penalty loss (weekly no-gift, missed birthday, family
        /// spillover, quest fail). Honors the same decay settings as daily decay:
        /// disabled / stop at cap / never stops / stop at heart level.
        /// Direct player actions (disliked gift, slingshot) are NOT gated.
        /// </summary>
        private static bool ShouldApplyLoss(Farmer farmer, NPC npc)
        {
            if (Config.DisableAllDecay) return false;
            return ShouldApplyDecay(farmer, npc, IsAtFriendshipCap(farmer, npc));
        }

        private static bool ShouldApplyDecay(Farmer farmer, NPC npc, bool atCap)
        {
            // Cap-based checks
            if (!Config.DecayNeverStops && Config.DecayStopsAtCap && atCap)
                return false;

            // Heart level threshold check
            if (Config.DecayStopsAtHearts > 0)
            {
                int hearts = farmer.getFriendshipHeartLevelForNPC(npc.Name);
                if (hearts >= Config.DecayStopsAtHearts)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Called from ModEntry.OnDayEnding — runs while day data is intact.
        /// Handles: weekly gift check, birthday penalty, family spillover, festival bonus,
        /// pending family gift bonuses, and gift-decline reset.
        /// </summary>
        internal static void OnDayEnding()
        {
            if (!Context.IsWorldReady) return;

            // Sunday = last day of a 7-day week (days 7, 14, 21, 28)
            bool isSunday = (Game1.dayOfMonth % 7) == 0;

            foreach (var farmer in Game1.getAllFarmers())
            {
                if (farmer?.friendshipData == null) continue;

                long fid = farmer.UniqueMultiplayerID;
                if (!_weeklyTalkLog.ContainsKey(fid))
                    _weeklyTalkLog[fid] = new HashSet<string>();

                // Record today's talks (also covers gifts, which set TalkedToToday through
                // the same checkAction flow) into the weekly log and into tomorrow's
                // decay-skip snapshot.
                var talkedToday = new HashSet<string>();
                foreach (var pair in farmer.friendshipData.Pairs)
                {
                    if (pair.Value.TalkedToToday)
                        talkedToday.Add(pair.Key);
                }
                _weeklyTalkLog[fid].UnionWith(talkedToday);
                _talkedToYesterday[fid] = talkedToday;

                foreach (var pair in farmer.friendshipData.Pairs)
                {
                    string npcName   = pair.Key;
                    var    friendship = pair.Value;
                    NPC?   npc        = Game1.getCharacterFromName(npcName);
                    if (npc == null) continue;

                    // ── Weekly gift check (Sunday night) ───────────────────

                    if (isSunday && Config.GiftsRequiredPerWeek > 0 && ShouldApplyLoss(farmer, npc))
                    {
                        if (friendship.GiftsThisWeek < Config.GiftsRequiredPerWeek)
                        {
                            float mult    = FriendshipHelper.GetLossMultiplier(npc, farmer, Config);
                            int   penalty = (int)(Config.NoGiftWeeklyPenalty * mult);
                            FriendshipHelper.ApplyFriendship(-penalty, npc, farmer, "weekly no-gift penalty");
                            Monitor.Log(
                                $"[BF] Weekly gift penalty -{penalty} to {npcName} " +
                                $"({friendship.GiftsThisWeek}/{Config.GiftsRequiredPerWeek} gifts).",
                                LogLevel.Trace);
                        }
                    }

                    // ── Missed birthday check ─────────────────────────────

                    if (npc.Birthday_Day    == Game1.dayOfMonth
                        && npc.Birthday_Season == Game1.currentSeason)
                    {
                        bool receivedGift = ModEntry.BirthdayTrack.DidReceiveBirthdayGift(npcName);

                        if (!receivedGift && ShouldApplyLoss(farmer, npc))
                        {
                            float mult    = FriendshipHelper.GetLossMultiplier(npc, farmer, Config);
                            int   penalty = (int)(Config.MissedBirthdayPenalty * mult);
                            FriendshipHelper.ApplyFriendship(-penalty, npc, farmer, "missed birthday penalty");
                            Monitor.Log(
                                $"[BF] Missed birthday penalty -{penalty} for {npcName}.",
                                LogLevel.Trace);

                            // Family spillover loss for missed birthday
                            if (Config.EnableFamilySpilloverLoss)
                            {
                                ApplyFamilyLoss(farmer, npcName,
                                    Config.FamilyMissedBirthdaySpillover,
                                    "missed birthday spillover");
                            }
                        }
                    }

                    // ── Weekly family no-talk spillover (Sunday night) ─────

                    if (isSunday && Config.EnableFamilySpilloverLoss)
                    {
                        bool talkedThisWeek = _weeklyTalkLog[fid].Contains(npcName);
                        if (!talkedThisWeek)
                        {
                            ApplyFamilyLoss(farmer, npcName,
                                Config.FamilyNoTalkWeeklySpillover,
                                "no-talk weekly spillover");
                        }
                    }
                }

                // Reset weekly talk log on Sunday (so Monday starts fresh)
                if (isSunday)
                    _weeklyTalkLog[fid].Clear();

                // ── Quest fail snapshot (compared tomorrow morning) ──────────
                TakeQuestSnapshot(farmer);

                // ── Pending family gift bonuses & social spillover ───────────

                foreach (var (npcName, giftFarmer) in ModEntry.PendingFamilyBonuses)
                {
                    if (Config.EnableSocialSpillover)
                    {
                        // Apply Friend of a Friend style social spillover
                        ApplySocialSpillover(giftFarmer, npcName, isGift: true);
                    }
                    else if (Config.EnableFamilyGiftBonus)
                    {
                        // Legacy family-only bonus
                        foreach (var familyName in FriendshipHelper.GetFamilyNames(npcName))
                        {
                            NPC? familyNpc = Game1.getCharacterFromName(familyName);
                            if (familyNpc == null) continue;

                            float mult  = FriendshipHelper.GetGainMultiplier(familyNpc, giftFarmer, Config);
                            int   bonus = (int)(Config.FamilyGiftBonusPoints * mult);
                            FriendshipHelper.ApplyFriendship(bonus, familyNpc, giftFarmer, $"family gift bonus (relative of {npcName})");
                            Monitor.Log(
                                $"[BF] Family gift bonus +{bonus} to {familyName} " +
                                $"(relative of {npcName}).", LogLevel.Trace);
                        }
                    }
                }
            }

            ModEntry.PendingFamilyBonuses.Clear();

            // ── Gift-decline yearly reset ──────────────────────────────────

            if (Config.EnableGiftDecline && Config.GiftDeclineResetDays > 0)
            {
                int totalDays = (Game1.year - 1) * 112
                              + SeasonToIndex(Game1.currentSeason) * 28
                              + Game1.dayOfMonth;
                if (totalDays % Config.GiftDeclineResetDays == 0)
                {
                    ModEntry.GiftDecline.ResetAll();
                    Monitor.Log("[BF] Gift decline reset (interval reached).", LogLevel.Info);
                }
            }
        }

        /// <summary>
        /// Festival attendance bonus — applied on the morning after a festival.
        /// Called from ModEntry.OnDayStarted.
        /// </summary>
        internal static void ApplyFestivalBonus()
        {
            if (!Config.EnableFestivalBonus || Config.FestivalAttendancePoints <= 0) return;
            if (!FestivalTracker.WasYesterdayFestival()) return;

            var farmer = Game1.player;
            int awarded = 0;

            foreach (var pair in farmer.friendshipData.Pairs)
            {
                string npcName = pair.Key;
                NPC?   npc     = Game1.getCharacterFromName(npcName);
                if (npc == null) continue;

                float mult  = FriendshipHelper.GetGainMultiplier(npc, farmer, Config);
                int   bonus = (int)(Config.FestivalAttendancePoints * mult);
                FriendshipHelper.ApplyFriendship(bonus, npc, farmer, "festival attendance bonus");
                awarded++;
            }

            if (awarded > 0)
                Monitor.Log($"[BF] Festival attendance bonus applied to {awarded} NPCs.", LogLevel.Info);
        }

        /// <summary>
        /// Pet friendship decay — applied on DayStarted after vanilla pet logic.
        /// Vanilla does not decay pet friendship; we apply our configured amount.
        /// </summary>
        internal static void ApplyPetDecay()
        {
            if (!Config.PetFriendshipDecays) return;
            if (!Context.IsWorldReady) return;

            var farmer = Game1.player;
            if (!farmer.hasPet()) return;

            var pet = farmer.getPet();
            if (pet == null) return;

            int decay = (int)(Config.DecayPerDay * Config.PetLossMultiplier);
            pet.friendshipTowardFarmer.Value =
                Math.Max(0, pet.friendshipTowardFarmer.Value - decay);

            Monitor.Log($"[BF] Pet friendship decay -{decay} applied.", LogLevel.Trace);
        }

        /// <summary>
        /// Farm animal friendship decay — applied on DayStarted.
        /// Vanilla does not decay farm animal friendship; we apply our configured amount.
        /// </summary>
        internal static void ApplyFarmAnimalDecay()
        {
            if (!Config.FarmAnimalFriendshipDecays) return;
            if (!Context.IsWorldReady) return;

            var farmer = Game1.player;
            int decay = (int)(Config.DecayPerDay * Config.NonRomanceableLowLossMultiplier);
            int animalsAffected = 0;

            // Iterate through all locations to find farm animals
            foreach (var location in Game1.locations)
            {
                // Check if location is a barn or coop by name
                string locName = location.Name ?? "";
                if (locName.Contains("Barn") || locName.Contains("Coop"))
                {
                    foreach (var animal in location.animals.Values)
                    {
                        if (animal.ownerID.Value == farmer.UniqueMultiplayerID)
                        {
                            animal.friendshipTowardFarmer.Value =
                                Math.Max(0, animal.friendshipTowardFarmer.Value - decay);
                            animalsAffected++;
                        }
                    }
                }
            }

            if (animalsAffected > 0)
                Monitor.Log($"[BF] Farm animal friendship decay -{decay} applied to {animalsAffected} animals.", LogLevel.Trace);
        }

        // ─────────────────────────────────────────────────────────────────────
        //  HELPERS
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Returns the vanilla decay amount the game subtracted (as a negative integer).
        /// Vanilla rules (from decompiled source):
        ///   - Spouse below 2500 pts: -20/day
        ///   - Spouse at/above 2500: 0
        ///   - Non-spouse at cap: 0
        ///   - Non-spouse below cap: -2/day
        /// </summary>
        // Returns the raw friendship change vanilla applied (typically negative — a loss).
        // Callers negate this to get the amount to restore.
        private static int GetVanillaDecay(Farmer farmer, NPC npc, bool atCap)
        {
            bool isSpouse = FriendshipHelper.IsMarried(npc, farmer);
            int  pts      = farmer.getFriendshipLevelForNPC(npc.Name);

            if (isSpouse)
                return pts < 2500 ? -20 : 0;

            return atCap ? 0 : -2;
        }

        private static bool IsAtFriendshipCap(Farmer farmer, NPC npc)
        {
            int pts = farmer.getFriendshipLevelForNPC(npc.Name);
            int cap = FriendshipHelper.GetFriendshipCap(npc, farmer, Config);
            // Vanilla stops spouse decay at 2500 even though spouses can go higher;
            // treat that as the decay cap so spouses at 10+ hearts don't start decaying.
            if (FriendshipHelper.IsMarried(npc, farmer))
                cap = Math.Min(cap, 2500);
            return pts >= cap;
        }

        private static void ApplyFamilyLoss(Farmer farmer, string npcName,
            int basePenalty, string reason)
        {
            foreach (var familyName in FriendshipHelper.GetFamilyNames(npcName))
            {
                NPC? familyNpc = Game1.getCharacterFromName(familyName);
                if (familyNpc == null) continue;
                if (!ShouldApplyLoss(farmer, familyNpc)) continue;

                float mult    = FriendshipHelper.GetLossMultiplier(familyNpc, farmer, Config);
                int   penalty = (int)(basePenalty * mult);
                FriendshipHelper.ApplyFriendship(-penalty, familyNpc, farmer, $"family {reason}");
                Monitor.Log(
                    $"[BF] Family {reason}: -{penalty} to {familyName}.",
                    LogLevel.Trace);
            }
        }

        /// <summary>
        /// Applies Friend of a Friend style social spillover.
        /// When you interact with an NPC, their friends and family also gain friendship.
        /// The bonus scales with your heart level with the original NPC.
        /// </summary>
        private static void ApplySocialSpillover(Farmer farmer, string npcName, bool isGift = false)
        {
            NPC? npc = Game1.getCharacterFromName(npcName);
            if (npc == null) return;

            int hearts = farmer.getFriendshipHeartLevelForNPC(npcName);
            int baseBonus = CalculateSpilloverBonus(hearts);

            if (baseBonus <= 0) return;

            foreach (var connectionName in FriendshipHelper.GetSocialConnections(npcName))
            {
                NPC? connectionNpc = Game1.getCharacterFromName(connectionName);
                if (connectionNpc == null) continue;

                float mult  = FriendshipHelper.GetGainMultiplier(connectionNpc, farmer, Config);
                int   bonus = (int)(baseBonus * mult);

                FriendshipHelper.ApplyFriendship(bonus, connectionNpc, farmer,
                    $"social spillover from {npcName}");

                Monitor.Log(
                    $"[BF] Social spillover +{bonus} to {connectionName} " +
                    $"(from {npcName}, {hearts} hearts).", LogLevel.Trace);

                // Show notification if enabled
                if (Config.ShowBonusNotifications && Config.EnableSocialSpillover)
                {
                    Game1.addHUDMessage(new HUDMessage(
                        $"{connectionName} appreciated your friendship with {npcName}"));
                }
            }
        }

        /// <summary>
        /// Calculates the base spillover bonus based on heart level and difficulty setting.
        /// </summary>
        private static int CalculateSpilloverBonus(int hearts)
        {
            return Config.SocialSpilloverDifficulty.ToLower() switch
            {
                "easy"   => GetEasySpilloverBonus(),
                "normal" => GetNormalSpilloverBonus(hearts),
                "hard"   => GetHardSpilloverBonus(hearts),
                _        => GetNormalSpilloverBonus(hearts)
            };
        }

        /// <summary>
        /// Easy difficulty: consistent generous flat bonuses regardless of heart level.
        /// </summary>
        private static int GetEasySpilloverBonus()
        {
            return 15; // Generous flat bonus
        }

        /// <summary>
        /// Normal difficulty: bonuses scale with heart level.
        /// Higher hearts = bigger bonuses to connections.
        /// </summary>
        private static int GetNormalSpilloverBonus(int hearts)
        {
            return hearts switch
            {
                <= 2  => 5,   // Budding friendship
                <= 4  => 8,   // Growing friendship
                <= 6  => 12,  // Blossoming friendship
                <= 8  => 16,  // Close bond
                <= 10 => 20,  // Strong connection
                <= 12 => 25,  // Powerful connection
                <= 14 => 30,  // Eternal bond (married)
                _     => 10   // Default fallback
            };
        }

        /// <summary>
        /// Hard difficulty: smaller scaling bonuses, more conservative.
        /// </summary>
        private static int GetHardSpilloverBonus(int hearts)
        {
            return hearts switch
            {
                <= 2  => 2,
                <= 4  => 4,
                <= 6  => 6,
                <= 8  => 8,
                <= 10 => 10,
                <= 12 => 12,
                <= 14 => 15,
                _     => 5
            };
        }

        // ─────────────────────────────────────────────────────────────────────
        //  QUEST FAIL PENALTY  (snapshot approach)
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Called from OnDayEnding (per farmer). Records every quest that currently
        /// has an NPC target + friendship reward so we can detect overnight expiry.
        /// </summary>
        private static void TakeQuestSnapshot(Farmer farmer)
        {
            if (!Config.EnableQuestFailPenalty || Config.QuestFailLossFraction <= 0f) return;

            long fid = farmer.UniqueMultiplayerID;
            var snap = new Dictionary<int, (string npcName, int friendshipReward)>();

            foreach (var quest in farmer.questLog)
            {
                try
                {
                    int questId = GetQuestInt(quest, "id");
                    if (questId <= 0) continue;

                    string? npcName = GetQuestString(quest, "target");
                    if (string.IsNullOrEmpty(npcName)) continue;

                    int reward = GetQuestInt(quest, "friendshipReward");
                    if (reward <= 0) continue;

                    snap[questId] = (npcName, reward);
                }
                catch (Exception ex)
                {
                    Monitor.Log($"[BF] Quest snapshot error for {quest.GetType().Name}: {ex.Message}", LogLevel.Warn);
                }
            }

            _questSnapshot[fid] = snap;

            if (snap.Count > 0)
                Monitor.Log($"[BF] Quest snapshot: {snap.Count} pending quest(s) for {farmer.Name}.", LogLevel.Debug);
        }

        /// <summary>
        /// Called from ModEntry.OnDayStarted. Compares each farmer's quest log against
        /// last night's snapshot — quests that disappeared overnight were failed.
        /// </summary>
        internal static void ApplyQuestFailPenalties()
        {
            if (!Config.EnableQuestFailPenalty || Config.QuestFailLossFraction <= 0f) return;
            if (!Context.IsWorldReady) return;

            foreach (var farmer in Game1.getAllFarmers())
            {
                long fid = farmer.UniqueMultiplayerID;
                if (!_questSnapshot.TryGetValue(fid, out var snap) || snap.Count == 0)
                {
                    _questSnapshot.Remove(fid);
                    continue;
                }

                // Build a set of quest IDs still active this morning
                var currentIds = new HashSet<int>();
                foreach (var quest in farmer.questLog)
                {
                    try
                    {
                        int qid = GetQuestInt(quest, "id");
                        if (qid > 0) currentIds.Add(qid);
                    }
                    catch { }
                }

                // Any snapshotted quest missing from the morning log expired overnight
                foreach (var (questId, (npcName, friendshipReward)) in snap)
                {
                    if (currentIds.Contains(questId)) continue;

                    NPC? npc = Game1.getCharacterFromName(npcName);
                    if (npc == null || !farmer.friendshipData.ContainsKey(npcName)) continue;
                    if (!ShouldApplyLoss(farmer, npc)) continue;

                    float lossMult = FriendshipHelper.GetLossMultiplier(npc, farmer, Config);
                    int penalty = (int)(friendshipReward * Config.QuestFailLossFraction * lossMult);
                    if (penalty <= 0) continue;

                    FriendshipHelper.ApplyFriendship(-penalty, npc, farmer, "quest fail penalty");
                    Monitor.Log(
                        $"[BF] Quest fail penalty -{penalty} to {npcName} " +
                        $"(would-be reward: {friendshipReward}).", LogLevel.Trace);
                }

                _questSnapshot.Remove(fid);
            }
        }

        /// <summary>Called from OnSaveLoaded to discard stale snapshot data.</summary>
        internal static void ClearQuestSnapshot()
        {
            _questSnapshot.Clear();
            _talkedToYesterday.Clear();
        }

        // Reflection helpers — handle both plain int/string and NetInt/NetString.

        internal static int GetQuestInt(object quest, string memberName)
        {
            var field = AccessTools.Field(quest.GetType(), memberName);
            var prop  = field == null ? AccessTools.Property(quest.GetType(), memberName) : null;
            object? val = field?.GetValue(quest) ?? prop?.GetValue(quest);

            if (val is int i) return i;
            if (val != null)
            {
                // NetInt and similar types expose a Value property
                var valueProp = val.GetType().GetProperty("Value");
                if (valueProp?.GetValue(val) is int v) return v;
            }
            return 0;
        }

        internal static string? GetQuestString(object quest, string memberName)
        {
            var field = AccessTools.Field(quest.GetType(), memberName);
            var prop  = field == null ? AccessTools.Property(quest.GetType(), memberName) : null;
            object? val = field?.GetValue(quest) ?? prop?.GetValue(quest);

            if (val is string s) return s;
            if (val != null)
            {
                var valueProp = val.GetType().GetProperty("Value");
                if (valueProp?.GetValue(val) is string v) return v;
                return val.ToString(); // NetString.ToString() returns the underlying string
            }
            return null;
        }

        private static int SeasonToIndex(string season) => season switch
        {
            "spring" => 0, "summer" => 1, "fall" => 2, "winter" => 3, _ => 0
        };
    }
}
