using System;
using System.Collections.Generic;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Monsters;
using StardewValley.Quests;

namespace AllinOneFriendship
{
    /// <summary>
    /// All Harmony patches.
    ///
    /// Patching philosophy:
    ///   • Talk — Prefix stashes friendship, Postfix measures vanilla delta and corrects it.
    ///   • Gift — Postfix adjusts after vanilla has already run.
    ///   • Heart-event choice — Prefix stashes, Postfix applies the choice multiplier.
    ///   • Spouse kiss — Prefix stashes, Postfix detects the +10 kiss delta and reroutes.
    ///   • Slingshot — Postfix adjusts vanilla's hard-coded -30 penalty.
    /// </summary>
    internal static class FriendshipPatches
    {
        private static ModConfig Config  => ModEntry.Config;
        private static IMonitor  Monitor => ModEntry.SMonitor;
        private static GiftDeclineManager  GiftDecline => ModEntry.GiftDecline;
        private static WitnessTracker      Witnesses   => ModEntry.Witnesses;

        // ── Quest reward state ────────────────────────────────────────────────
        private static string? _questRewardNpc;
        private static int     _questRewardSnapshot;

        // ── Bug-fix flag ──────────────────────────────────────────────────────
        // Gift-giving goes through NPC.checkAction → tryToReceiveActiveObject → receiveGift.
        // Talk_Postfix also fires after checkAction and sees the gift delta as a "talk" delta,
        // then "corrects" it down to TalkPoints. This flag tells Talk_Postfix to skip when
        // a gift was already processed during this checkAction call.
        private static bool _giftWasGiven = false;

        // ── Extra-gift / diminishing-return state ─────────────────────────────
        private static readonly Dictionary<string, int> _extraGiftsToday = new();
        private static int  _currentExtraGiftIndex = -1; // -1 = first daily gift; 0+ = Nth extra
        private static bool _extraGiftInProgress   = false;
        private static int  _savedGiftsToday;
        private static int  _savedGiftsThisWeek;

        // ── Registration ──────────────────────────────────────────────────────

        internal static void Register(Harmony harmony)
        {
            var type = typeof(FriendshipPatches);

            Patch(harmony, AccessTools.Method(typeof(NPC), nameof(NPC.checkAction)),
                prefix:  new HarmonyMethod(type, nameof(Talk_Prefix)),
                postfix: new HarmonyMethod(type, nameof(Talk_Postfix)));

            Patch(harmony, AccessTools.Method(typeof(NPC), nameof(NPC.receiveGift)),
                prefix:  new HarmonyMethod(type, nameof(Gift_Prefix)),
                postfix: new HarmonyMethod(type, nameof(Gift_Postfix)));

            // SDV 1.6: Projectile.behaviorOnCollision calls behaviorOnCollisionWithMonster
            // for ALL NPC hits (monsters and villagers alike). We filter to non-monster
            // social NPCs inside the postfix.
            Patch(harmony,
                AccessTools.Method(typeof(StardewValley.Projectiles.BasicProjectile),
                    nameof(StardewValley.Projectiles.BasicProjectile.behaviorOnCollisionWithMonster)),
                postfix: new HarmonyMethod(type, nameof(Slingshot_Postfix)));

            Patch(harmony, AccessTools.Method(typeof(Event), nameof(Event.answerDialogue)),
                prefix:  new HarmonyMethod(type, nameof(HeartEvent_Prefix)),
                postfix: new HarmonyMethod(type, nameof(HeartEvent_Postfix)));

            Patch(harmony, AccessTools.Method(typeof(Quest), nameof(Quest.questComplete)),
                prefix:  new HarmonyMethod(type, nameof(QuestComplete_Prefix)),
                postfix: new HarmonyMethod(type, nameof(QuestComplete_Postfix)));

            // TODO: These two patches on tryToReceiveActiveObject could be merged into a single Patch call,
            // combining Kiss and ExtraGift prefix/postfix logic. Skipped for now because Kiss_Prefix uses
            // `out int __state` (friendship stash) while ExtraGift_Prefix uses different shared state
            // (_savedGiftsToday etc.), making a safe merge non-trivial.
            Patch(harmony, AccessTools.Method(typeof(NPC), nameof(NPC.tryToReceiveActiveObject)),
                prefix:  new HarmonyMethod(type, nameof(Kiss_Prefix)),
                postfix: new HarmonyMethod(type, nameof(Kiss_Postfix)));

            Patch(harmony, AccessTools.Method(typeof(NPC), nameof(NPC.tryToReceiveActiveObject)),
                prefix:  new HarmonyMethod(type, nameof(ExtraGift_Prefix)),
                postfix: new HarmonyMethod(type, nameof(ExtraGift_Postfix)));

            Monitor.Log("[AllinOneFriendship] All Harmony patches applied.", LogLevel.Debug);
        }

        /// <summary>
        /// Patches a method, logging a warning and skipping gracefully if the method
        /// could not be found (e.g. renamed/removed in a newer SDV version).
        /// </summary>
        private static void Patch(Harmony harmony, System.Reflection.MethodInfo? original,
            HarmonyMethod? prefix = null, HarmonyMethod? postfix = null)
        {
            string patchName = prefix?.method?.Name ?? postfix?.method?.Name ?? "?";

            if (original == null)
            {
                Monitor.Log(
                    $"[AllinOneFriendship] Skipped patch '{patchName}' — target method not found in this SDV version.",
                    LogLevel.Warn);
                return;
            }

            try
            {
                harmony.Patch(original, prefix, postfix);
            }
            catch (Exception ex)
            {
                Monitor.Log(
                    $"[AllinOneFriendship] Failed to apply patch '{patchName}' — {ex.Message}",
                    LogLevel.Error);
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        //  TALK
        // ─────────────────────────────────────────────────────────────────────

        private static void Talk_Prefix(NPC __instance, Farmer who, out int __state)
        {
            _giftWasGiven = false; // reset before each checkAction call
            __state = (Context.IsWorldReady && who != null)
                ? who.getFriendshipLevelForNPC(__instance.Name)
                : -1;
        }

        private static void Talk_Postfix(NPC __instance, Farmer who, int __state)
        {
            // A gift was given through this checkAction call — Gift_Postfix already
            // applied the correct points. Skip the talk correction to avoid clobbering
            // the gift delta down to TalkPoints.
            if (_giftWasGiven) { _giftWasGiven = false; return; }

            if (!Context.IsWorldReady || who == null || __state < 0) return;

            int after        = who.getFriendshipLevelForNPC(__instance.Name);
            int vanillaDelta = after - __state;

            // Only intercept genuine talk-point additions (positive delta).
            // Vanilla gives +20 for a normal greeting, +10 when the NPC is busy.
            // With Book_Friendship (1.1×) those become 22 and 11 respectively.
            if (vanillaDelta <= 0) return;

            float bookMult = FriendshipHelper.GetBookMultiplier(who);
            // We detect "busy" by comparing to the expected busy-talk value (10 or 11).
            bool npcWasBusy = (vanillaDelta == (int)(10 * bookMult));

            int desiredBase = npcWasBusy ? Config.TalkWhileBusyPoints : Config.TalkPoints;
            float mult      = FriendshipHelper.GetGainMultiplier(__instance, who, Config);
            int desired     = (int)(desiredBase * mult * bookMult);

            int adjustment = desired - vanillaDelta;
            string talkKind = npcWasBusy ? "talk (busy)" : "talk";
            FriendshipHelper.ApplyFriendship(adjustment, __instance, who, talkKind, immediateEvent: true, logAmount: desired, bypassGameMultipliers: true);

            // Witness bonus fires on talk too
            if (Config.EnableWitnessBonus && desired > 0)
                ApplyWitnessBonus(who, __instance);
        }

        // ─────────────────────────────────────────────────────────────────────
        //  GIFT
        // ─────────────────────────────────────────────────────────────────────

        private static void Gift_Prefix(NPC __instance, Farmer giver, out int __state)
        {
            _giftWasGiven = true; // signal Talk_Postfix to skip — a gift is being processed
            __state = (Context.IsWorldReady && giver != null && __instance != null)
                ? giver.getFriendshipLevelForNPC(__instance.Name)
                : int.MinValue;
        }

        private static void Gift_Postfix(NPC __instance,
            StardewValley.Object o, Farmer giver,
            bool updateGiftLimitInfo, float friendshipChangeMultiplier, bool showResponse,
            int __state)
        {
            if (!Context.IsWorldReady || giver == null || __instance == null || o == null) return;
            if (__state == int.MinValue) return;

            try
            {
                int taste = __instance.getGiftTasteForThisItem(o);
                int actualVanillaDelta = giver.getFriendshipLevelForNPC(__instance.Name) - __state;

                bool isBirthday  = Game1.dayOfMonth   == __instance.Birthday_Day
                                   && Game1.currentSeason == __instance.Birthday_Season;
                bool isWinterStar = Game1.currentSeason == "winter"
                                   && Game1.dayOfMonth  == 25;

                // Precise birthday-gift tracking
                if (isBirthday && taste != NPC.gift_taste_dislike && taste != NPC.gift_taste_hate)
                    ModEntry.BirthdayTrack.RecordBirthdayGift(__instance.Name);

                // ── Blue Jazz cheat item — bypass everything else ─────────────

                if (Config.EnableBlueJazzCheatItem && o.QualifiedItemId == "(O)597")
                {
                    int correction = Config.BlueJazzFriendshipGrant - actualVanillaDelta;
                    FriendshipHelper.ApplyFriendship(correction, __instance, giver, "blue jazz cheat", immediateEvent: true, logAmount: Config.BlueJazzFriendshipGrant, bypassGameMultipliers: true);
                    return;
                }

                // ── Stardrop Tea detection ───────────────────────────────────

                bool isStarDropTea = o.QualifiedItemId == "(O)434";

                // ── Base points ──────────────────────────────────────────────

                int basePoints = isStarDropTea
                    ? 250 // Stardrop Tea gives a flat 250 points in vanilla
                    : taste switch
                    {
                        NPC.gift_taste_love    =>  Config.GiftLovedPoints,
                        NPC.gift_taste_like    =>  Config.GiftLikedPoints,
                        NPC.gift_taste_neutral =>  Config.GiftNeutralPoints,
                        NPC.gift_taste_dislike => -Config.DislikedGiftPenalty,
                        NPC.gift_taste_hate    => -Config.HatedGiftPenalty,
                        _                      => 0
                    };

                // ── Special occasion multipliers ─────────────────────────────

                float occasionMult = 1f;

                if (isStarDropTea && (isBirthday || isWinterStar))
                {
                    // Stardrop Tea uses its own occasion multiplier on special days
                    // (vanilla: 3× on birthday / Winter Star, giving 750 points)
                    occasionMult = Config.StarDropTeaSpecialMultiplier;
                }
                else if (isBirthday)
                {
                    occasionMult = Config.BirthdayGiftMultiplier;
                }
                else if (isWinterStar)
                {
                    occasionMult = Config.WinterStarGiftMultiplier;
                }

                int desiredPoints = (int)(basePoints * occasionMult);

                // ── Quality multiplier (vanilla: silver +10%, gold +25%, iridium +50%) ──

                if (desiredPoints > 0)
                {
                    float qualityMult = o.Quality switch
                    {
                        1 => 1.1f,
                        2 => 1.25f,
                        4 => 1.5f,
                        _ => 1f
                    };
                    desiredPoints = (int)(desiredPoints * qualityMult);
                }

                // ── Gift decline ─────────────────────────────────────────────

                if (Config.EnableGiftDecline
                    && (taste == NPC.gift_taste_love || taste == NPC.gift_taste_like)
                    && desiredPoints > 0)
                {
                    int offset = GiftDecline.RecordGift(
                        __instance.Name, o.QualifiedItemId, Config);

                    desiredPoints = offset switch
                    {
                        >= 2                              => (int)(Config.GiftNeutralPoints * occasionMult),
                        >= 1 when taste == NPC.gift_taste_love => (int)(Config.GiftLikedPoints  * occasionMult),
                        _                                 => desiredPoints
                    };
                }

                // ── Category multiplier ──────────────────────────────────────

                float catMult = desiredPoints >= 0
                    ? FriendshipHelper.GetGainMultiplier(__instance, giver, Config)
                    : FriendshipHelper.GetLossMultiplier(__instance, giver, Config);

                desiredPoints = (int)(desiredPoints * catMult);

                // ── Book multiplier (Friendships 101) ────────────────────────
                // changeFriendship() applies 1.1× only to positive amounts, so we match
                // that here and then bypass changeFriendship to avoid double-applying it.
                float giftBookMult = FriendshipHelper.GetBookMultiplier(giver);
                if (desiredPoints > 0)
                    desiredPoints = (int)(desiredPoints * giftBookMult);

                // ── Diminishing returns for extra daily gifts ─────────────────
                // _currentExtraGiftIndex: -1 = first gift of day (full value),
                //   0 = first extra, 1 = second extra, etc.
                if (Config.EnableGiftDiminishingReturns && desiredPoints > 0 && _currentExtraGiftIndex >= 0)
                {
                    float reduction = Config.GiftDiminishingReturnReduction / 100f;
                    float drMult    = (float)Math.Pow(1f - reduction, _currentExtraGiftIndex + 1);
                    desiredPoints   = (int)(desiredPoints * Math.Max(0f, drMult));
                }
                _currentExtraGiftIndex = -1; // always reset after each gift

                // ── Correct vanilla delta ────────────────────────────────────
                // Use the actual observed delta rather than a theoretical estimate so that
                // other mods changing friendshipChangeMultiplier or gift taste don't break us.

                int adjustment = desiredPoints - actualVanillaDelta;
                string tasteLabel = isStarDropTea
                    ? "Stardrop Tea"
                    : taste switch
                    {
                        NPC.gift_taste_love    => "loved gift",
                        NPC.gift_taste_like    => "liked gift",
                        NPC.gift_taste_neutral => "neutral gift",
                        NPC.gift_taste_dislike => "disliked gift",
                        NPC.gift_taste_hate    => "hated gift",
                        _                      => "gift"
                    };
                string occasionLabel = isBirthday ? " (birthday)" : isWinterStar ? " (winter star)" : string.Empty;
                FriendshipHelper.ApplyFriendship(adjustment, __instance, giver, tasteLabel + occasionLabel, immediateEvent: true, logAmount: desiredPoints, bypassGameMultipliers: true);

                // ── Witness & family bonuses ─────────────────────────────────

                if (Config.EnableWitnessBonus && desiredPoints > 0)
                    ApplyWitnessBonus(giver, __instance);

                if (Config.EnableFamilyGiftBonus && desiredPoints > 0)
                    ModEntry.PendingFamilyBonuses[__instance.Name] = giver;
            }
            catch (Exception ex)
            {
                Monitor.Log($"[AllinOneFriendship] Error in Gift_Postfix: {ex}", LogLevel.Error);
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        //  SLINGSHOT HIT
        // ─────────────────────────────────────────────────────────────────────

        // Postfix for BasicProjectile.behaviorOnCollisionWithMonster(NPC n, GameLocation location).
        // Fires for both monsters and villagers — filtered to social NPCs inside.
        private static void Slingshot_Postfix(
            StardewValley.Projectiles.BasicProjectile __instance,
            NPC n, GameLocation location)
        {
            if (!Context.IsWorldReady) return;

            // Skip actual monsters — only care about social NPCs
            if (n is StardewValley.Monsters.Monster) return;

            // Skip if the NPC has no friendship data with any farmer (shouldn't happen
            // for villagers, but guards against custom non-social NPCs)
            if (!Game1.player.friendshipData.ContainsKey(n.Name)) return;

            try
            {
                // Resolve the farmer who fired — GetPlayerWhoFiredMe is private,
                // so call it via reflection; fall back to Game1.player in single-player.
                var getPlayerMethod = AccessTools.Method(
                    typeof(StardewValley.Projectiles.BasicProjectile), "GetPlayerWhoFiredMe");
                Farmer who = getPlayerMethod?.Invoke(__instance, new object[] { location }) as Farmer
                             ?? Game1.player;
                if (who == null) return;

                // Vanilla hard-codes -30 for slingshot hits on NPCs.
                const int VanillaPenalty = -30;
                float mult     = FriendshipHelper.GetLossMultiplier(n, who, Config);
                int desired    = -(int)(Config.SlingshotHitPenalty * mult);
                int adjustment = desired - VanillaPenalty;

                FriendshipHelper.ApplyFriendship(adjustment, n, who, "slingshot hit",
                    immediateEvent: true, logAmount: desired);
            }
            catch (Exception ex)
            {
                Monitor.Log($"[AllinOneFriendship] Error in Slingshot_Postfix: {ex}", LogLevel.Error);
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        //  HEART-EVENT CHOICE
        // ─────────────────────────────────────────────────────────────────────

        // Per-call state stored in thread-local fields (Harmony Prefix/Postfix
        // pairs on the same thread are synchronous, so statics are safe here).
        private static int  _preEventFriendship;
        private static NPC? _eventNpc;

        private static void HeartEvent_Prefix(Event __instance)
        {
            _eventNpc = null;
            _preEventFriendship = 0;
            if (!Context.IsWorldReady || !Config.EnableHeartEventChoiceModifier) return;
            if (__instance?.actors == null) return;

            // Find the first NPC actor who has a friendship entry with the player.
            foreach (var actor in __instance.actors)
            {
                if (actor is NPC npc && Game1.player.friendshipData.ContainsKey(npc.Name))
                {
                    _eventNpc = npc;
                    _preEventFriendship = Game1.player.getFriendshipLevelForNPC(npc.Name);
                    break;
                }
            }
        }

        private static void HeartEvent_Postfix(Event __instance)
        {
            if (!Context.IsWorldReady || !Config.EnableHeartEventChoiceModifier) return;
            if (_eventNpc == null) return;

            try
            {
                int after = Game1.player.getFriendshipLevelForNPC(_eventNpc.Name);
                int delta = after - _preEventFriendship;
                if (delta == 0) return; // Unscored response

                // Correct choice = positive delta, wrong = negative.
                float modifier = delta > 0
                    ? Config.HeartEventCorrectChoiceMultiplier
                    : Config.HeartEventWrongChoiceMultiplier;

                // We want: finalDelta = delta * modifier
                // Currently we have delta already applied, so add (modifier - 1) * delta
                int adjustment = (int)(delta * (modifier - 1f));
                string choiceLabel = delta > 0 ? "heart event correct choice" : "heart event wrong choice";
                // logAmount = total final delta (vanilla delta + our adjustment).
                // bypassGameMultipliers: delta already includes the book bonus (1.1×) —
                // bypassing changeFriendship avoids re-applying it to the positive adjustment.
                FriendshipHelper.ApplyFriendship(adjustment, _eventNpc, Game1.player, choiceLabel, immediateEvent: true, logAmount: delta + adjustment, bypassGameMultipliers: true);
            }
            catch (Exception ex)
            {
                Monitor.Log($"[AllinOneFriendship] Error in HeartEvent_Postfix: {ex}", LogLevel.Error);
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        //  SPOUSE KISS
        // ─────────────────────────────────────────────────────────────────────

        private static void Kiss_Prefix(NPC __instance, Farmer who, out int __state)
        {
            __state = (Context.IsWorldReady && who != null && FriendshipHelper.IsMarried(__instance, who))
                ? who.getFriendshipLevelForNPC(__instance.Name)
                : -1;
        }

        private static void Kiss_Postfix(NPC __instance, Farmer who, int __state)
        {
            if (!Context.IsWorldReady || who == null || __state < 0) return;
            if (!FriendshipHelper.IsMarried(__instance, who)) return;

            int after  = who.getFriendshipLevelForNPC(__instance.Name);
            int delta  = after - __state;

            // Vanilla morning kiss grants +10; with Book_Friendship active, changeFriendship
            // applies 1.1× to positive amounts → (int)(10 * 1.1) = 11.
            // tryToReceiveActiveObject handles many interactions — filter by the exact delta.
            int expectedKissDelta = (int)(10f * FriendshipHelper.GetBookMultiplier(who));
            if (delta == expectedKissDelta)
                ModEntry.OnSpouseKiss(__instance, who, expectedKissDelta);
        }

        // ─────────────────────────────────────────────────────────────────────
        //  QUEST COMPLETION REWARD
        // ─────────────────────────────────────────────────────────────────────

        private static void QuestComplete_Prefix(Quest __instance)
        {
            _questRewardNpc = null;
            if (!Context.IsWorldReady || Config.QuestRewardMultiplier == 1f) return;

            string? npcName = DecayManager.GetQuestString(__instance, "target");
            if (string.IsNullOrEmpty(npcName)) return;

            _questRewardNpc      = npcName;
            _questRewardSnapshot = Game1.player.getFriendshipLevelForNPC(npcName);
        }

        private static void QuestComplete_Postfix(Quest __instance)
        {
            if (!Context.IsWorldReady || _questRewardNpc == null) return;

            string npcName = _questRewardNpc;
            _questRewardNpc = null;

            int after = Game1.player.getFriendshipLevelForNPC(npcName);
            int delta = after - _questRewardSnapshot;
            if (delta <= 0) return;

            int desired    = (int)(delta * Config.QuestRewardMultiplier);
            int adjustment = desired - delta;
            if (adjustment == 0) return;

            var npc = Game1.getCharacterFromName(npcName);
            if (npc == null) return;

            FriendshipHelper.ApplyFriendship(adjustment, npc, Game1.player, "quest reward",
                immediateEvent: true, logAmount: desired, bypassGameMultipliers: true);
        }

        // ─────────────────────────────────────────────────────────────────────
        //  SHARED HELPERS
        // ─────────────────────────────────────────────────────────────────────

        private static void ApplyWitnessBonus(Farmer farmer, NPC target)
        {
            foreach (var witness in FriendshipHelper.GetWitnesses(farmer, target, Config.WitnessRadius))
            {
                bool grant = Witnesses.RecordAndCheck(
                    witness.Name, Config.WitnessStackExponentially);
                if (!grant) continue;

                float mult = FriendshipHelper.GetGainMultiplier(witness, farmer, Config);
                int pts    = (int)(Config.WitnessBonusPoints * mult);
                if (pts > 0)
                    FriendshipHelper.ApplyFriendship(pts, witness, farmer, "witness bonus", immediateEvent: true);
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        //  EXTRA DAILY GIFTS
        // ─────────────────────────────────────────────────────────────────────

        // Prefix on NPC.tryToReceiveActiveObject — allows extra gifts per day by
        // temporarily resetting the gift counters so vanilla's limit check passes.
        private static void ExtraGift_Prefix(NPC __instance, Farmer who, bool probe)
        {
            if (probe || !Context.IsWorldReady || Config.ExtraGiftsPerDay <= 0) return;
            if (who == null || !who.friendshipData.ContainsKey(__instance.Name)) return;

            var fd = who.friendshipData[__instance.Name];
            if (fd.GiftsToday < 1) return; // first gift of the day — vanilla handles it normally

            _extraGiftsToday.TryGetValue(__instance.Name, out int extraCount);
            if (extraCount >= Config.ExtraGiftsPerDay) return; // player hit our daily extra limit

            // Temporarily zero out the counters so vanilla's gift-limit check passes.
            // ExtraGift_Postfix restores them so the extra gift doesn't affect
            // the daily/weekly totals tracked by vanilla.
            _savedGiftsToday    = fd.GiftsToday;
            _savedGiftsThisWeek = fd.GiftsThisWeek;
            fd.GiftsToday       = 0;
            fd.GiftsThisWeek    = 0;
            _extraGiftInProgress   = true;
            _currentExtraGiftIndex = extraCount; // used by Gift_Postfix for DR calculation
        }

        // Postfix on NPC.tryToReceiveActiveObject — restores gift counters.
        private static void ExtraGift_Postfix(NPC __instance, Farmer who, bool __result)
        {
            if (!_extraGiftInProgress) return;
            _extraGiftInProgress = false;

            if (who != null && who.friendshipData.TryGetValue(__instance.Name, out var fd))
            {
                fd.GiftsToday    = _savedGiftsToday;
                fd.GiftsThisWeek = _savedGiftsThisWeek;
            }

            if (__result)
            {
                // Gift was accepted — advance the extra-gift counter for this NPC.
                _extraGiftsToday.TryGetValue(__instance.Name, out int c);
                _extraGiftsToday[__instance.Name] = c + 1;
                // _currentExtraGiftIndex was already reset in Gift_Postfix.
            }
            else
            {
                // Gift was denied despite our counter reset (e.g. item not giftable).
                // Gift_Postfix never ran, so _currentExtraGiftIndex wasn't reset yet.
                _currentExtraGiftIndex = -1;
            }
        }

        /// <summary>Clear per-NPC extra-gift tracking at day boundary.</summary>
        internal static void ClearExtraGiftTracking()
        {
            _extraGiftsToday.Clear();
            _currentExtraGiftIndex = -1;
        }
    }
}
