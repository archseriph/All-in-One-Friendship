using System.Collections.Generic;

namespace AllinOneFriendship
{
    /// <summary>
    /// All user-configurable values. Vanilla defaults are set here so the mod is
    /// transparent out-of-the-box. Every field is exposed through GMCM.
    /// </summary>
    public class ModConfig
    {
        // ─────────────────────────────────────────────────────────────────────
        //  FRIENDSHIP GAIN — absolute point values
        // ─────────────────────────────────────────────────────────────────────

        // Daily talk
        public int TalkPoints { get; set; } = 20;
        public int TalkWhileBusyPoints { get; set; } = 10;
        public bool EnableBusyPenalty { get; set; } = false;
        public int BusyPenaltyPoints { get; set; } = 10;

        // Gifts (base reaction values; multipliers below for special occasions)
        public int GiftLovedPoints { get; set; } = 80;
        public int GiftLikedPoints { get; set; } = 45;
        public int GiftNeutralPoints { get; set; } = 20;

        // Extra daily gifts beyond the vanilla one-per-day limit
        public int   ExtraGiftsPerDay               { get; set; } = 0;
        public bool  EnableGiftDiminishingReturns   { get; set; } = false;
        public float GiftDiminishingReturnReduction { get; set; } = 20f; // percent per extra gift

        // Birthday / Winter Star multipliers applied ON TOP of the base gift value
        public float BirthdayGiftMultiplier { get; set; } = 8f;
        public float WinterStarGiftMultiplier { get; set; } = 5f;
        // Multiplier applied to Stardrop Tea when given on birthday or Winter Star
        // (vanilla gives 750 points, which is 250 × 3)
        public float StarDropTeaSpecialMultiplier { get; set; } = 3f;

        // Events
        public int MovieOutingPoints { get; set; } = 200;
        public int MovieSnackPoints { get; set; } = 25;
        public int SpouseFirstKissPoints { get; set; } = 10;
        public int FestivalAttendancePoints { get; set; } = 10; // dream: all NPCs at a festival

        // Heart-event choices
        public bool EnableHeartEventChoiceModifier { get; set; } = true;
        public float HeartEventCorrectChoiceMultiplier { get; set; } = 1.5f;
        public float HeartEventWrongChoiceMultiplier { get; set; } = 0.5f;

        // ─────────────────────────────────────────────────────────────────────
        //  FRIENDSHIP LOSS — use negative integers in config, stored as int
        //  (the code subtracts the absolute value, so signs here just serve
        //   as documentation; the actual application always subtracts)
        // ─────────────────────────────────────────────────────────────────────

        // Daily passive decay
        public int DecayPerDay { get; set; } = 2;           // vanilla ~2/day

        // Weekly gift check (applied Sunday night)
        public int GiftsRequiredPerWeek { get; set; } = 1;  // 1 or 2
        public int NoGiftWeeklyPenalty { get; set; } = 20;

        // Negative interactions
        public int MissedBirthdayPenalty { get; set; } = 80;
        public int DislikedGiftPenalty { get; set; } = 20;
        public int HatedGiftPenalty { get; set; } = 40;
        public int SlingshotHitPenalty { get; set; } = 30;

        // Quest rewards and fail penalty
        /// <summary>Multiplier applied to the friendship reward gained on quest completion. 1.0 = vanilla.</summary>
        public float QuestRewardMultiplier   { get; set; } = 1f;
        public bool  EnableQuestFailPenalty  { get; set; } = true;
        /// <summary>Fraction of the quest's friendship reward applied as a loss when it expires. Default 0.5 = half.</summary>
        public float QuestFailLossFraction   { get; set; } = 0.5f;

        // Social spillover (Friend of a Friend style — disabled by default)
        public bool EnableSocialSpillover { get; set; } = false;
        public string SocialSpilloverDifficulty { get; set; } = "normal"; // easy, normal, hard
        
        // Family spillover losses (legacy — use SocialSpillover instead)
        public bool EnableFamilySpilloverLoss { get; set; } = false;
        public int FamilyMissedBirthdaySpillover { get; set; } = 20;
        public int FamilyNoTalkWeeklySpillover { get; set; } = 5;

        // ─────────────────────────────────────────────────────────────────────
        //  PER-CATEGORY MULTIPLIERS
        //  1.0 = no change, 0.5 = half, 2.0 = double
        // ─────────────────────────────────────────────────────────────────────

        public float MarriedGainMultiplier { get; set; } = 1f;
        public float MarriedLossMultiplier { get; set; } = 1f;

        public float RomanceableHighGainMultiplier { get; set; } = 1f;   // 8+ hearts
        public float RomanceableHighLossMultiplier { get; set; } = 1f;

        public float RomanceableLowGainMultiplier { get; set; } = 1f;    // <8 hearts
        public float RomanceableLowLossMultiplier { get; set; } = 1f;

        public float NonRomanceableHighGainMultiplier { get; set; } = 1f; // 8+ hearts
        public float NonRomanceableHighLossMultiplier { get; set; } = 1f;

        public float NonRomanceableLowGainMultiplier { get; set; } = 1f;  // <8 hearts
        public float NonRomanceableLowLossMultiplier { get; set; } = 1f;

        // Early-hearts band: NPCs (non-married) at or below this heart level get an
        // extra gain/loss multiplier stacked ON TOP of the category multipliers above.
        // 0 = disabled. E.g. threshold 4, gain 1.5, loss 0.5 = easier early friendship.
        public int   EarlyHeartsThreshold      { get; set; } = 0;
        public float EarlyHeartsGainMultiplier { get; set; } = 1f;
        public float EarlyHeartsLossMultiplier { get; set; } = 1f;

        public float PetGainMultiplier { get; set; } = 1f;
        public float PetLossMultiplier { get; set; } = 1f;

        // ─────────────────────────────────────────────────────────────────────
        //  PROXIMITY FRIENDSHIP
        //  Passively gain friendship with NPCs you spend time near.
        // ─────────────────────────────────────────────────────────────────────

        public bool EnableProximityFriendship  { get; set; } = false;

        /// <summary>Tile radius (square/Chebyshev distance) around the player.</summary>
        public int  ProximityRadius            { get; set; } = 2;

        /// <summary>How many 10-minute game ticks between each friendship award.</summary>
        public int  ProximityIntervalTicks     { get; set; } = 1;

        /// <summary>Friendship points awarded per interval (before category multipliers).</summary>
        public int  ProximityPointsPerInterval { get; set; } = 1;

        /// <summary>NPC must be nearby in two consecutive scans before earning points.</summary>
        public bool ProximityRequireConsecutive { get; set; } = true;

        // ─────────────────────────────────────────────────────────────────────
        //  WITNESS & FAMILY GAIN (dream features)
        // ─────────────────────────────────────────────────────────────────────

        public bool EnableWitnessBonus { get; set; } = false;
        public int WitnessRadius { get; set; } = 5;         // tiles
        public int WitnessBonusPoints { get; set; } = 5;
        public bool WitnessStackExponentially { get; set; } = false;

        public bool EnableFamilyGiftBonus { get; set; } = false;
        public int FamilyGiftBonusPoints { get; set; } = 10;
        public bool FamilyBirthdayGiftBonusToo { get; set; } = true;
        
        // Notifications
        public bool ShowBonusNotifications { get; set; } = false;

        // Festival attendance bonus (all NPCs in current location)
        public bool EnableFestivalBonus { get; set; } = false;

        // ─────────────────────────────────────────────────────────────────────
        //  GIFT DECLINE (GiftDecline parity)
        // ─────────────────────────────────────────────────────────────────────

        public bool EnableGiftDecline { get; set; } = false;
        public int GiftDeclineResetDays { get; set; } = 112;  // 0 = never
        public int GiftDeclineMaxDeviation { get; set; } = 2;
        public int GiftDeclineReduceAfterGifts { get; set; } = 3;
        public bool GiftDeclineSharedInMultiplayer { get; set; } = true;

        // ─────────────────────────────────────────────────────────────────────
        //  DECAY BEHAVIOUR TOGGLES
        // ─────────────────────────────────────────────────────────────────────

        public bool DecayStopsAtCap { get; set; } = true;     // vanilla behaviour
        public bool DecayNeverStops { get; set; } = false;    // from FriendshipDecay
        public bool DisableAllDecay { get; set; } = false;    // soft cheat
        public bool PetFriendshipDecays { get; set; } = false;

        // Individual decay toggles
        public bool FarmAnimalFriendshipDecays { get; set; } = false;

        // Stop decay at heart level threshold (0 = disabled, 1-14 = heart level)
        // When set, decay stops for NPCs at or above this heart level
        public int DecayStopsAtHearts { get; set; } = 0;

        // ─────────────────────────────────────────────────────────────────────
        //  MAX HEARTS / CHEAT ITEMS
        // ─────────────────────────────────────────────────────────────────────

        public int SpouseMaxHearts { get; set; } = 14;  // vanilla; up to 20 allowed

        public bool EnableBlueJazzCheatItem { get; set; } = false;
        // Giving Blue Jazz to an NPC grants this many friendship points
        public int BlueJazzFriendshipGrant { get; set; } = 2500;

        // ─────────────────────────────────────────────────────────────────────
        //  MULTIPLE SPOUSES MOD COMPAT
        //  When enabled, all married NPCs use the Married multipliers instead
        //  of vanilla single-spouse logic. Works with all multi-spouse mods.
        // ─────────────────────────────────────────────────────────────────────

        public bool MultipleSpousesModActive { get; set; } = false;
        // Each spouse kiss beyond the first still counts
        public bool CountMultipleSpouseKisses { get; set; } = false;

        // ─────────────────────────────────────────────────────────────────────
        //  DEBUGGING
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Controls friendship change logging.
        ///   "None"      — no logging
        ///   "Daily"     — logs overnight events (decay, penalties, bonuses applied at day boundaries)
        ///   "Immediate" — logs real-time interactions (talk, gift, kiss, etc.) AND daily events
        /// </summary>
        public string FriendshipLogging { get; set; } = "None";

        // ─────────────────────────────────────────────────────────────────────
        //  INTERNAL DATA (not shown in GMCM — used by GiftDecline sub-system)
        // ─────────────────────────────────────────────────────────────────────

        // npcName → (itemId → offsetSteps). Persisted via SMAPI data API.
        // This is intentionally NOT in GMCM; it's managed at runtime.
        [System.Text.Json.Serialization.JsonIgnore]
        public Dictionary<string, Dictionary<string, int>> GiftTasteOffsets
            => _giftTasteOffsets;

        private readonly Dictionary<string, Dictionary<string, int>> _giftTasteOffsets
            = new();

        // Gift counts per NPC per item, for the ReduceAfterXGifts threshold
        [System.Text.Json.Serialization.JsonIgnore]
        public Dictionary<string, Dictionary<string, int>> GiftCounts
            => _giftCounts;

        private readonly Dictionary<string, Dictionary<string, int>> _giftCounts
            = new();

        // ─────────────────────────────────────────────────────────────────────
        //  PER-NPC CUSTOMIZATION
        // ─────────────────────────────────────────────────────────────────────
        
        /// <summary>Per-NPC friendship gain multiplier. Applied on top of category multipliers.</summary>
        public Dictionary<string, float> NpcFriendshipMultipliers { get; set; } = new();
        
        /// <summary>Base starting hearts for each NPC when creating a new save.</summary>
        public Dictionary<string, int> NpcBaseFriendshipHearts { get; set; } = new();

        /// <summary>Get NPC friendship multiplier, returns 1.0 if not configured.</summary>
        public float GetNpcMultiplier(string npcName)
        {
            return NpcFriendshipMultipliers.TryGetValue(npcName, out var mult) ? mult : 1f;
        }

         /// <summary>Get NPC base starting hearts, returns 0 if not configured.</summary>
         public int GetNpcBaseHearts(string npcName)
         {
             return NpcBaseFriendshipHearts.TryGetValue(npcName, out var hearts) ? hearts : 0;
         }

         // Selected NPC for dropdown customization
         public string SelectedNpcForCustomization { get; set; } = "Abigail";
     }
 }
