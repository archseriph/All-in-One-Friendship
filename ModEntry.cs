using System.Collections.Generic;
using HarmonyLib;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace AllinOneFriendship
{
    /// <summary>
    /// SMAPI entry point. Owns all shared state and wires events to subsystems.
    /// </summary>
    public class ModEntry : Mod
    {
        // ── Shared state (accessed by patch classes) ──────────────────────────

        public static ModConfig            Config              { get; internal set; } = new();
        public static IMonitor             SMonitor            { get; private set; }  = null!;
        internal static GiftDeclineManager   GiftDecline       { get; private set; }  = null!;
        internal static BirthdayTracker      BirthdayTrack     { get; private set; }  = null!;
        internal static WitnessTracker       Witnesses          { get; private set; }  = null!;

        /// <summary>
        /// True if a Negative Hearts mod is detected. When active, friendship values
        /// are allowed to go below zero and decay behaviour is not clamped.
        /// </summary>
        internal static bool NegativeHeartsActive { get; private set; } = false;

        // Known UniqueIDs for negative-hearts mods. Extend this list as needed.
        private static readonly string[] NegativeHeartModIds =
        {
            "Shekurika.NegativeHearts",
            "NegativeHearts",
        };

        /// <summary>
        /// NPCs gifted today whose family members should receive the overnight bonus.
        /// Key = NPC name, Value = the gifting farmer.
        /// Cleared in DecayManager.OnDayEnding after processing.
        /// </summary>
        public static readonly Dictionary<string, Farmer> PendingFamilyBonuses = new();

        // Tracks which NPC spouses have been kissed today (per farmer multi-player id → set of names)
        private static readonly Dictionary<long, HashSet<string>> _kissedToday = new();

        // ── SMAPI entry ───────────────────────────────────────────────────────

        public override void Entry(IModHelper helper)
        {
            SMonitor      = Monitor;
            Config        = helper.ReadConfig<ModConfig>();
            GiftDecline   = new GiftDeclineManager(helper.Data, Monitor);
            BirthdayTrack = new BirthdayTracker(helper.Data);
            Witnesses     = new WitnessTracker();

            // Register Harmony patches
            var harmony = new Harmony(ModManifest.UniqueID);
            FriendshipPatches.Register(harmony);

            // SMAPI events
            helper.Events.GameLoop.GameLaunched += OnGameLaunched;
            helper.Events.GameLoop.SaveLoaded   += OnSaveLoaded;
            helper.Events.GameLoop.Saving       += OnSaving;
            helper.Events.GameLoop.DayStarted   += OnDayStarted;
            helper.Events.GameLoop.DayEnding    += OnDayEnding;
            helper.Events.GameLoop.TimeChanged  += OnTimeChanged;
            helper.Events.Player.Warped         += OnWarped;

            Monitor.Log("All-in-One Friendship loaded.", LogLevel.Info);
        }

        // ── GameLaunched ──────────────────────────────────────────────────────

        private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
        {
            // Detect any negative-hearts mod
            foreach (var id in NegativeHeartModIds)
            {
                if (Helper.ModRegistry.IsLoaded(id))
                {
                    NegativeHeartsActive = true;
                    Monitor.Log($"Negative Hearts mod detected ({id}) — friendship will be allowed below zero.", LogLevel.Info);
                    break;
                }
            }

            // Optional: Generic Mod Config Menu
            GmcmHelper.Register(ModManifest, Helper, Config);
        }

        // ── Save lifecycle ────────────────────────────────────────────────────

        private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
        {
            GiftDecline.Load();
            BirthdayTrack.Load();
            _kissedToday.Clear();
            PendingFamilyBonuses.Clear();
            DecayManager.ClearQuestSnapshot();
            FriendshipPatches.ClearExtraGiftTracking();

            // Apply per-NPC base starting hearts for new saves only.
            // "New save" = day 1 of year 1, before any days have passed.
            if (Game1.year == 1 && Game1.dayOfMonth == 1 && Game1.stats.DaysPlayed <= 1)
                ApplyBaseFriendshipHearts();

            // Populate NPC list for GMCM dropdown (lazy loading)
            GmcmHelper.PopulateNpcDropdownIfNeeded();

            Monitor.Log("All-in-One Friendship save data loaded.", LogLevel.Debug);
        }
        private void OnTimeChanged(object? sender, TimeChangedEventArgs e)
        {
            ProximityManager.OnTimeChanged();
        }

        private void OnWarped(object? sender, WarpedEventArgs e)
        {
            // Reset proximity tracking on location change so stale "nearby" state
            // from the previous map doesn't carry over to the new one.
            ProximityManager.Clear();
        }

        private void OnDayStarted(object? sender, DayStartedEventArgs e)
        {
            // Clear daily trackers
            _kissedToday.Clear();
            Witnesses.Clear();
            FriendshipPatches.ClearExtraGiftTracking();
            ProximityManager.Clear();

            // Fix up decay delta now that vanilla has run
            DecayManager.FixDecayOnDayStart();

            // Festival attendance bonus (checks if yesterday was a festival)
            DecayManager.ApplyFestivalBonus();

            // Pet decay
            DecayManager.ApplyPetDecay();

            // Farm animal decay
            DecayManager.ApplyFarmAnimalDecay();

            // Quest fail penalty — diff against last night's snapshot
            DecayManager.ApplyQuestFailPenalties();

            // Populate NPC list for GMCM dropdown (lazy loading) - covers new games
            GmcmHelper.PopulateNpcDropdownIfNeeded();
        }

        /// <summary>
        /// Sets the initial friendship points for NPCs that have a base-hearts value
        /// configured. Only runs on brand-new saves (year 1, day 1, no days played).
        /// </summary>
        private static void ApplyBaseFriendshipHearts()
        {
            if (Config.NpcBaseFriendshipHearts.Count == 0) return;

            var farmer = Game1.player;
            int applied = 0;

            foreach (var (npcName, hearts) in Config.NpcBaseFriendshipHearts)
            {
                if (hearts <= 0) continue;

                NPC? npc = Game1.getCharacterFromName(npcName);
                if (npc == null) continue;

                int points = hearts * 250;

                // Add to existing data if present, or initialise from zero.
                if (farmer.friendshipData.ContainsKey(npcName))
                {
                    // Only raise — never lower existing friendship.
                    if (farmer.friendshipData[npcName].Points < points)
                    {
                        int delta = points - farmer.friendshipData[npcName].Points;
                        farmer.changeFriendship(delta, npc);
                        applied++;
                    }
                }
                else
                {
                    // NPC not yet met — create a fresh friendship entry.
                    farmer.friendshipData[npcName] = new Friendship { Points = points };
                    applied++;
                }
            }

            if (applied > 0)
                SMonitor.Log($"[AllinOneFriendship] Applied base friendship to {applied} NPC(s).", LogLevel.Info);
        }

        private void OnSaving(object? sender, SavingEventArgs e)
        {
            GiftDecline.Save();
            BirthdayTrack.Save();
        }

        // ── Day ending ────────────────────────────────────────────────────────

        private void OnDayEnding(object? sender, DayEndingEventArgs e)
        {
            // Weekly gift check, birthday penalties, family spillover, etc.
            DecayManager.OnDayEnding();
        }

        // ── Spouse kiss (called by FriendshipPatches.Kiss_Postfix) ───────────

        internal static void OnSpouseKiss(NPC spouse, Farmer farmer, int vanillaKissDelta)
        {
            long fid = farmer.UniqueMultiplayerID;
            if (!_kissedToday.ContainsKey(fid))
                _kissedToday[fid] = new HashSet<string>();

            bool alreadyKissed = _kissedToday[fid].Contains(spouse.Name);

            // If we're allowing multiple kiss bonuses (PS feature) OR this is the first kiss:
            if (!alreadyKissed || Config.CountMultipleSpouseKisses)
            {
                // Vanilla already gave vanillaKissDelta for this kiss (10 normally, 11 with
                // Book_Friendship). We replace that with our configured value, including the
                // book bonus. bypassGameMultipliers avoids double-applying it.
                float mult     = FriendshipHelper.GetGainMultiplier(spouse, farmer, Config);
                float bookMult = FriendshipHelper.GetBookMultiplier(farmer);
                int   desired  = (int)(Config.SpouseFirstKissPoints * mult * bookMult);
                int   adjustment = desired - vanillaKissDelta;

                FriendshipHelper.ApplyFriendship(adjustment, spouse, farmer, "spouse kiss", immediateEvent: true, logAmount: desired, bypassGameMultipliers: true);

                _kissedToday[fid].Add(spouse.Name);
            }
            else
            {
                // Second+ kiss and CountMultipleSpouseKisses is off:
                // Vanilla doesn't give points for subsequent kisses anyway, so nothing to undo.
                // (The delta in the patch fires only on the first vanilla kiss.)
            }
        }
    }
}
