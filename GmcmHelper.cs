using StardewModdingAPI;
using System;
using System.Linq;

namespace AllinOneFriendship
{
    /// <summary>
    /// Registers all config values with Generic Mod Config Menu (optional dependency).
    ///
    /// NPC-specific options require game content to be loaded, so they can't be
    /// registered at GameLaunched. Instead, PopulateNpcDropdownIfNeeded() is called
    /// from SaveLoaded/DayStarted and does a full Unregister + re-Register once
    /// NPC data is available.
    /// </summary>
    internal static class GmcmHelper
    {
        // Stored so PopulateNpcDropdownIfNeeded can trigger a re-register later.
        private static IManifest? _manifest;
        private static IModHelper? _helper;
        private static bool        _npcListReady = false;

        // ── Entry point ───────────────────────────────────────────────────────

        internal static void Register(IManifest manifest, IModHelper helper, ModConfig _)
        {
            _manifest = manifest;
            _helper   = helper;

            var gmcm = helper.ModRegistry.GetApi<IGenericModConfigMenuApi>(
                "spacechase0.GenericModConfigMenu");
            if (gmcm == null) return;

            gmcm.Register(
                mod:   manifest,
                reset: () => ModEntry.Config = new ModConfig(),
                save:  () => helper.WriteConfig(ModEntry.Config));

            // ── Friendship Gain ───────────────────────────────────────────────

            gmcm.AddSectionTitle(manifest, () => "Friendship Gain");
            gmcm.AddParagraph(manifest, () =>
                "Points earned from positive interactions. Set any value to 0 to disable that trigger.");

            AddInt(gmcm, manifest, "Talking",
                "Once per day. Vanilla: 20",
                c => c.TalkPoints, (c, v) => c.TalkPoints = v, 0, 1000, 20);

            AddInt(gmcm, manifest, "Talking while busy",
                "When the NPC is doing something. Vanilla: 10",
                c => c.TalkWhileBusyPoints, (c, v) => c.TalkWhileBusyPoints = v, 0, 1000, 10);

            gmcm.AddBoolOption(manifest,
                name:     () => "Busy talk subtracts points",
                tooltip:  () => "When on, talking to a busy NPC costs points instead of gaining them.",
                getValue: () => ModEntry.Config.EnableBusyPenalty,
                setValue: v => ModEntry.Config.EnableBusyPenalty = v);

            AddInt(gmcm, manifest, "Busy talk penalty",
                "Points lost when talking to a busy NPC (only when enabled above). Default: 10",
                c => c.BusyPenaltyPoints, (c, v) => c.BusyPenaltyPoints = v, 0, 1000, 10);

            gmcm.AddSectionTitle(manifest, () => "Gifts");

            AddInt(gmcm, manifest, "Loved gift",   "Vanilla: 80", c => c.GiftLovedPoints,   (c, v) => c.GiftLovedPoints   = v, 0, 2000, 80);
            AddInt(gmcm, manifest, "Liked gift",   "Vanilla: 45", c => c.GiftLikedPoints,   (c, v) => c.GiftLikedPoints   = v, 0, 2000, 45);
            AddInt(gmcm, manifest, "Neutral gift", "Vanilla: 20", c => c.GiftNeutralPoints, (c, v) => c.GiftNeutralPoints = v, 0, 2000, 20);

            gmcm.AddSectionTitle(manifest, () => "Extra Daily Gifts");
            gmcm.AddParagraph(manifest, () =>
                "Allow giving more than one gift per NPC per day. Extra gifts do not count toward the weekly gift limit.");

            AddInt(gmcm, manifest, "Extra gifts per day",
                "Additional gifts allowed per NPC beyond the first. 0 = vanilla (one gift per day).",
                c => c.ExtraGiftsPerDay, (c, v) => c.ExtraGiftsPerDay = v, 0, 10, 0);

            gmcm.AddBoolOption(manifest,
                name:     () => "Diminishing returns on extra gifts",
                tooltip:  () => "The first gift is full value. Each extra gift after that gives less. " +
                                "Controlled by the reduction % below.",
                getValue: () => ModEntry.Config.EnableGiftDiminishingReturns,
                setValue: v => ModEntry.Config.EnableGiftDiminishingReturns = v);

            AddFloat(gmcm, manifest, "Diminishing return reduction %",
                "How much less each successive extra gift is worth compared to the previous one. " +
                "20 = each extra gives 20% less than the one before it (first extra: 80%, second: 64%, etc.).",
                c => c.GiftDiminishingReturnReduction,
                (c, v) => c.GiftDiminishingReturnReduction = v,
                0f, 100f, 20f, 5f);

            AddFloat(gmcm, manifest, "Birthday multiplier",
                "Multiplied onto gift value on the NPC's birthday. Vanilla: x8",
                c => c.BirthdayGiftMultiplier, (c, v) => c.BirthdayGiftMultiplier = v, 1f, 20f, 8f, 0.5f);

            AddFloat(gmcm, manifest, "Winter Star multiplier",
                "Multiplied onto Secret Santa gift value. Vanilla: x5",
                c => c.WinterStarGiftMultiplier, (c, v) => c.WinterStarGiftMultiplier = v, 1f, 20f, 5f, 0.5f);

            AddFloat(gmcm, manifest, "Stardrop Tea bonus",
                "Extra multiplier when Stardrop Tea is the birthday or Winter Star gift. Vanilla: x3",
                c => c.StarDropTeaSpecialMultiplier, (c, v) => c.StarDropTeaSpecialMultiplier = v, 1f, 10f, 3f, 0.5f);

            gmcm.AddSectionTitle(manifest, () => "Events & Interactions");

            AddInt(gmcm, manifest, "Movie outing",          "Vanilla: 200", c => c.MovieOutingPoints,     (c, v) => c.MovieOutingPoints     = v, 0, 2000, 200);
            AddInt(gmcm, manifest, "Movie snack",           "Vanilla: 25",  c => c.MovieSnackPoints,      (c, v) => c.MovieSnackPoints      = v, 0, 500,  25);
            AddInt(gmcm, manifest, "First spouse kiss/day", "Vanilla: 10",  c => c.SpouseFirstKissPoints, (c, v) => c.SpouseFirstKissPoints = v, 0, 500,  10);

            gmcm.AddBoolOption(manifest,
                name:     () => "Heart event choice modifier",
                tooltip:  () => "Multiply friendship based on whether you picked the right answer in a heart event.",
                getValue: () => ModEntry.Config.EnableHeartEventChoiceModifier,
                setValue: v => ModEntry.Config.EnableHeartEventChoiceModifier = v);

            AddFloat(gmcm, manifest, "Correct choice multiplier",
                "Multiplier for the right heart event answer. Default: x1.5",
                c => c.HeartEventCorrectChoiceMultiplier, (c, v) => c.HeartEventCorrectChoiceMultiplier = v, 0f, 5f, 1.5f, 0.05f);

            AddFloat(gmcm, manifest, "Wrong choice multiplier",
                "Multiplier for the wrong heart event answer. Default: x0.5",
                c => c.HeartEventWrongChoiceMultiplier, (c, v) => c.HeartEventWrongChoiceMultiplier = v, 0f, 3f, 0.5f, 0.05f);

            // ── Friendship Loss ───────────────────────────────────────────────

            gmcm.AddSectionTitle(manifest, () => "Friendship Loss");
            gmcm.AddParagraph(manifest, () =>
                "Penalties from ignoring NPCs, giving bad gifts, and other negative interactions.");

            AddInt(gmcm, manifest, "Daily decay",
                "Points lost per day from not talking. Vanilla: 2",
                c => c.DecayPerDay, (c, v) => c.DecayPerDay = v, 0, 100, 2);

            AddInt(gmcm, manifest, "Gifts needed per week",
                "Miss this and you get the weekly penalty on Sunday night. Vanilla: 1",
                c => c.GiftsRequiredPerWeek, (c, v) => c.GiftsRequiredPerWeek = v, 0, 2, 1);

            AddInt(gmcm, manifest, "No-gift weekly penalty",
                "Points docked Sunday night when the gift quota isn't met. Default: 20",
                c => c.NoGiftWeeklyPenalty, (c, v) => c.NoGiftWeeklyPenalty = v, 0, 500, 20);

            AddInt(gmcm, manifest, "Missed birthday penalty",
                "Points docked when you forget an NPC's birthday. Vanilla: 80",
                c => c.MissedBirthdayPenalty, (c, v) => c.MissedBirthdayPenalty = v, 0, 2000, 80);

            AddInt(gmcm, manifest, "Disliked gift penalty", "Vanilla: 20", c => c.DislikedGiftPenalty, (c, v) => c.DislikedGiftPenalty = v, 0, 500, 20);
            AddInt(gmcm, manifest, "Hated gift penalty",    "Vanilla: 40", c => c.HatedGiftPenalty,    (c, v) => c.HatedGiftPenalty    = v, 0, 500, 40);
            AddInt(gmcm, manifest, "Slingshot hit penalty", "Vanilla: 30", c => c.SlingshotHitPenalty, (c, v) => c.SlingshotHitPenalty = v, 0, 500, 30);

            AddFloat(gmcm, manifest, "Quest reward multiplier",
                "Scales the friendship gained when completing a Help Wanted quest. " +
                "1.0 = vanilla (150 pts for item delivery), 2.0 = double, 0.5 = half.",
                c => c.QuestRewardMultiplier, (c, v) => c.QuestRewardMultiplier = v, 0f, 5f, 1f, 0.1f);

            gmcm.AddBoolOption(manifest,
                name:     () => "Quest fail penalty",
                tooltip:  () => "Lose friendship when a Help Wanted quest expires without being completed. " +
                                "Amount is a fraction of what you'd have gained on completion.",
                getValue: () => ModEntry.Config.EnableQuestFailPenalty,
                setValue: v => ModEntry.Config.EnableQuestFailPenalty = v);

            AddFloat(gmcm, manifest, "Quest fail loss fraction",
                "Fraction of the quest's friendship reward lost on failure. " +
                "1.0 = lose the full reward amount, 0.5 = lose half. Vanilla reward for item delivery: 150 pts.",
                c => c.QuestFailLossFraction, (c, v) => c.QuestFailLossFraction = v, 0f, 1f, 0.5f, 0.05f);

            // ── Decay Behaviour ───────────────────────────────────────────────

            gmcm.AddSectionTitle(manifest, () => "Decay Behaviour");

            gmcm.AddTextOption(manifest,
                name:    () => "Decay mode",
                tooltip: () =>
                    "Stop at cap: decay halts once you hit max hearts (vanilla).\n" +
                    "Never stops: decay continues even at max hearts.\n" +
                    "Disabled: friendship never drops from inactivity.",
                getValue: () =>
                    ModEntry.Config.DisableAllDecay ? "disabled"    :
                    ModEntry.Config.DecayNeverStops ? "never_stops" : "stop_at_cap",
                setValue: v =>
                {
                    ModEntry.Config.DisableAllDecay = v == "disabled";
                    ModEntry.Config.DecayNeverStops = v == "never_stops";
                    ModEntry.Config.DecayStopsAtCap = v == "stop_at_cap";
                },
                allowedValues: new[] { "stop_at_cap", "never_stops", "disabled" },
                formatAllowedValue: v => v switch
                {
                    "stop_at_cap"  => "Stop at cap (vanilla)",
                    "never_stops"  => "Never stops",
                    "disabled"     => "Disabled",
                    _              => v
                });

            AddInt(gmcm, manifest, "Stop decay at heart level",
                "NPCs at or above this heart level won't decay at all. 0 = off.",
                c => c.DecayStopsAtHearts, (c, v) => c.DecayStopsAtHearts = v, 0, 14, 0);

            gmcm.AddBoolOption(manifest,
                name:     () => "Pet friendship decays",
                tooltip:  () => "Apply daily decay to your pet too. Vanilla: off.",
                getValue: () => ModEntry.Config.PetFriendshipDecays,
                setValue: v => ModEntry.Config.PetFriendshipDecays = v);

            gmcm.AddBoolOption(manifest,
                name:     () => "Farm animal friendship decays",
                tooltip:  () => "Apply daily decay to farm animals (cows, chickens, etc.). Vanilla: off.",
                getValue: () => ModEntry.Config.FarmAnimalFriendshipDecays,
                setValue: v => ModEntry.Config.FarmAnimalFriendshipDecays = v);

            // ── Category Multipliers ──────────────────────────────────────────

            gmcm.AddSectionTitle(manifest, () => "Category Multipliers");
            gmcm.AddParagraph(manifest, () =>
                "Multiply all gains or losses for a whole NPC category. " +
                "1.0 = vanilla. Stacks with per-NPC multipliers.");

            AddCategoryMultipliers(gmcm, manifest, "Married",
                c => c.MarriedGainMultiplier,            (c, v) => c.MarriedGainMultiplier            = v,
                c => c.MarriedLossMultiplier,            (c, v) => c.MarriedLossMultiplier            = v);
            AddCategoryMultipliers(gmcm, manifest, "Romanceable (8+ hearts)",
                c => c.RomanceableHighGainMultiplier,    (c, v) => c.RomanceableHighGainMultiplier    = v,
                c => c.RomanceableHighLossMultiplier,    (c, v) => c.RomanceableHighLossMultiplier    = v);
            AddCategoryMultipliers(gmcm, manifest, "Romanceable (<8 hearts)",
                c => c.RomanceableLowGainMultiplier,     (c, v) => c.RomanceableLowGainMultiplier     = v,
                c => c.RomanceableLowLossMultiplier,     (c, v) => c.RomanceableLowLossMultiplier     = v);
            AddCategoryMultipliers(gmcm, manifest, "Non-romanceable (8+ hearts)",
                c => c.NonRomanceableHighGainMultiplier, (c, v) => c.NonRomanceableHighGainMultiplier = v,
                c => c.NonRomanceableHighLossMultiplier, (c, v) => c.NonRomanceableHighLossMultiplier = v);
            AddCategoryMultipliers(gmcm, manifest, "Non-romanceable (<8 hearts)",
                c => c.NonRomanceableLowGainMultiplier,  (c, v) => c.NonRomanceableLowGainMultiplier  = v,
                c => c.NonRomanceableLowLossMultiplier,  (c, v) => c.NonRomanceableLowLossMultiplier  = v);
            gmcm.AddSectionTitle(manifest, () => "Early Hearts Band");
            gmcm.AddParagraph(manifest, () =>
                "Extra multipliers for NPCs at or below a low heart level (not spouses). " +
                "Stacks with the category multipliers above. Example: threshold 4, gain 1.5, loss 0.5 " +
                "makes early friendships easier; use the 8+ hearts categories to make late hearts harder.");
            AddInt(gmcm, manifest, "Early hearts threshold",
                "NPCs at or below this heart level use the early-hearts multipliers. 0 = off.",
                c => c.EarlyHeartsThreshold, (c, v) => c.EarlyHeartsThreshold = v, 0, 14, 0);
            AddFloat(gmcm, manifest, "Early hearts — gain",
                "Extra multiplier on friendship gains at or below the threshold.",
                c => c.EarlyHeartsGainMultiplier, (c, v) => c.EarlyHeartsGainMultiplier = v, 0f, 4f, 1f);
            AddFloat(gmcm, manifest, "Early hearts — loss",
                "Extra multiplier on friendship losses and decay at or below the threshold.",
                c => c.EarlyHeartsLossMultiplier, (c, v) => c.EarlyHeartsLossMultiplier = v, 0f, 4f, 1f);

            AddCategoryMultipliers(gmcm, manifest, "Pet",
                c => c.PetGainMultiplier,                (c, v) => c.PetGainMultiplier                = v,
                c => c.PetLossMultiplier,                (c, v) => c.PetLossMultiplier                = v);

            // ── Social Features ───────────────────────────────────────────────

            gmcm.AddSectionTitle(manifest, () => "Social Features");
            gmcm.AddParagraph(manifest, () =>
                "These spread friendship beyond the NPC you directly interacted with. " +
                "Relationships are defined in social_circles.json — edit it freely to add custom NPCs or change existing ones.");

            gmcm.AddSectionTitle(manifest, () => "Witness Bonus");

            gmcm.AddBoolOption(manifest,
                name:     () => "Enable witness bonus",
                tooltip:  () => "NPCs standing nearby when you talk to or gift someone also gain a small friendship boost.",
                getValue: () => ModEntry.Config.EnableWitnessBonus,
                setValue: v => ModEntry.Config.EnableWitnessBonus = v);

            AddInt(gmcm, manifest, "Witness radius (tiles)",
                "How close an NPC needs to be to count as a witness. Default: 5",
                c => c.WitnessRadius, (c, v) => c.WitnessRadius = v, 1, 20, 5);

            AddInt(gmcm, manifest, "Witness bonus points",
                "Points each witness gains per event. Default: 5",
                c => c.WitnessBonusPoints, (c, v) => c.WitnessBonusPoints = v, 0, 200, 5);

            gmcm.AddBoolOption(manifest,
                name:     () => "Stack witness bonus exponentially",
                tooltip:  () => "Each time the same NPC witnesses something, the bonus doubles (x1, x2, x4...).",
                getValue: () => ModEntry.Config.WitnessStackExponentially,
                setValue: v => ModEntry.Config.WitnessStackExponentially = v);

            gmcm.AddSectionTitle(manifest, () => "Proximity Friendship");
            gmcm.AddParagraph(manifest, () =>
                "Passively gain friendship with NPCs you spend time near — no interaction required. " +
                "Category and per-NPC multipliers apply. Gains are capped at the configured heart limit.");

            gmcm.AddBoolOption(manifest,
                name:     () => "Enable proximity friendship",
                tooltip:  () => "Automatically gain friendship points with nearby NPCs over time.",
                getValue: () => ModEntry.Config.EnableProximityFriendship,
                setValue: v => ModEntry.Config.EnableProximityFriendship = v);

            AddInt(gmcm, manifest, "Radius (tiles)",
                "Square tile radius around you that counts as 'nearby'. 2 = a 5×5 area centred on the player.",
                c => c.ProximityRadius, (c, v) => c.ProximityRadius = v, 0, 20, 2);

            AddInt(gmcm, manifest, "Interval (10-min ticks)",
                "How many 10-minute game ticks between each friendship award. " +
                "1 = every 10 min, 6 = every hour, 12 = every 2 hours.",
                c => c.ProximityIntervalTicks, (c, v) => c.ProximityIntervalTicks = v, 1, 24, 1);

            AddInt(gmcm, manifest, "Points per interval",
                "Friendship points awarded each time the interval fires (before multipliers). " +
                "250 points = 1 heart. Default: 1",
                c => c.ProximityPointsPerInterval, (c, v) => c.ProximityPointsPerInterval = v, 0, 500, 1);

            gmcm.AddBoolOption(manifest,
                name:     () => "Require consecutive presence",
                tooltip:  () => "When on, an NPC must have been nearby during the previous scan AND the current one " +
                                "before earning points. Prevents one-time walk-bys from counting. Recommended: on.",
                getValue: () => ModEntry.Config.ProximityRequireConsecutive,
                setValue: v => ModEntry.Config.ProximityRequireConsecutive = v);

            gmcm.AddSectionTitle(manifest, () => "Social Spillover");
            gmcm.AddParagraph(manifest, () =>
                "When you gift or talk to an NPC, their friends and family gain points too. " +
                "Who counts as a friend or family is defined in social_circles.json.");

            gmcm.AddBoolOption(manifest,
                name:     () => "Enable social spillover",
                tooltip:  () => "Friends and family of NPCs you interact with also gain friendship.",
                getValue: () => ModEntry.Config.EnableSocialSpillover,
                setValue: v => ModEntry.Config.EnableSocialSpillover = v);

            gmcm.AddTextOption(manifest,
                name:    () => "Spillover difficulty",
                tooltip: () =>
                    "Easy: flat generous bonuses regardless of hearts.\n" +
                    "Normal: scales with how many hearts you have.\n" +
                    "Hard: smaller scaling bonuses.",
                getValue: () => ModEntry.Config.SocialSpilloverDifficulty,
                setValue: v => ModEntry.Config.SocialSpilloverDifficulty = v,
                allowedValues: new[] { "easy", "normal", "hard" },
                formatAllowedValue: v => v switch
                {
                    "easy"   => "Easy",
                    "normal" => "Normal",
                    "hard"   => "Hard",
                    _        => v
                });

            gmcm.AddBoolOption(manifest,
                name:     () => "Show bonus notifications",
                tooltip:  () => "Show on-screen messages when spillover bonuses happen.",
                getValue: () => ModEntry.Config.ShowBonusNotifications,
                setValue: v => ModEntry.Config.ShowBonusNotifications = v);

            gmcm.AddSectionTitle(manifest, () => "Family Gift Bonus");
            gmcm.AddParagraph(manifest, () =>
                "Simpler alternative to social spillover — only family benefits, only from gifts. " +
                "Ignored when social spillover is enabled.");

            gmcm.AddBoolOption(manifest,
                name:     () => "Enable family gift bonus",
                tooltip:  () => "Family members of an NPC you gifted gain friendship overnight.",
                getValue: () => ModEntry.Config.EnableFamilyGiftBonus,
                setValue: v => ModEntry.Config.EnableFamilyGiftBonus = v);

            AddInt(gmcm, manifest, "Family gift bonus points",
                "Points each family member gains. Default: 10",
                c => c.FamilyGiftBonusPoints, (c, v) => c.FamilyGiftBonusPoints = v, 0, 500, 10);

            gmcm.AddBoolOption(manifest,
                name:     () => "Family spillover losses",
                tooltip:  () => "Family members also lose friendship when you miss a birthday or don't talk all week.",
                getValue: () => ModEntry.Config.EnableFamilySpilloverLoss,
                setValue: v => ModEntry.Config.EnableFamilySpilloverLoss = v);

            gmcm.AddSectionTitle(manifest, () => "Festival Bonus");

            gmcm.AddBoolOption(manifest,
                name:     () => "Enable festival attendance bonus",
                tooltip:  () => "All NPCs at a festival gain friendship the morning after.",
                getValue: () => ModEntry.Config.EnableFestivalBonus,
                setValue: v => ModEntry.Config.EnableFestivalBonus = v);

            AddInt(gmcm, manifest, "Festival attendance points",
                "Points gained per festival. Default: 10",
                c => c.FestivalAttendancePoints, (c, v) => c.FestivalAttendancePoints = v, 0, 500, 10);

            // ── Gift Fatigue ──────────────────────────────────────────────────

            gmcm.AddSectionTitle(manifest, () => "Gift Fatigue");
            gmcm.AddParagraph(manifest, () =>
                "NPCs get a bit bored of the same gift over and over. " +
                "Loved -> Liked -> Neutral after too many repeats. Resets on a timer.");

            gmcm.AddBoolOption(manifest,
                name:     () => "Enable gift fatigue",
                tooltip:  () => "After giving the same gift enough times, it starts losing effectiveness.",
                getValue: () => ModEntry.Config.EnableGiftDecline,
                setValue: v => ModEntry.Config.EnableGiftDecline = v);

            AddInt(gmcm, manifest, "Reset after (days)",
                "Taste drift resets after this many days. 0 = never. Default: 112 (one in-game year)",
                c => c.GiftDeclineResetDays, (c, v) => c.GiftDeclineResetDays = v, 0, 1000, 112);

            AddInt(gmcm, manifest, "Max taste drop",
                "How many levels a taste can fall. 2 = loved can become neutral at worst. Default: 2",
                c => c.GiftDeclineMaxDeviation, (c, v) => c.GiftDeclineMaxDeviation = v, 0, 4, 2);

            AddInt(gmcm, manifest, "Gifts before it drops",
                "How many times you can give the same gift before the effect kicks in. Default: 3",
                c => c.GiftDeclineReduceAfterGifts, (c, v) => c.GiftDeclineReduceAfterGifts = v, 1, 50, 3);

            gmcm.AddBoolOption(manifest,
                name:     () => "Shared drift in multiplayer",
                tooltip:  () => "If one player causes taste drift for an NPC/item, all players see it.",
                getValue: () => ModEntry.Config.GiftDeclineSharedInMultiplayer,
                setValue: v => ModEntry.Config.GiftDeclineSharedInMultiplayer = v);

            // ── Compatibility ─────────────────────────────────────────────────

            gmcm.AddSectionTitle(manifest, () => "Compatibility");

            gmcm.AddBoolOption(manifest,
                name:     () => "Using a multiple spouses mod",
                tooltip:  () => "Turn this on if you use any mod that lets you marry more than one NPC. " +
                                "All married NPCs will use the Married category multipliers.",
                getValue: () => ModEntry.Config.MultipleSpousesModActive,
                setValue: v => ModEntry.Config.MultipleSpousesModActive = v);

            gmcm.AddBoolOption(manifest,
                name:     () => "Count every spouse kiss",
                tooltip:  () => "Each spouse kiss grants friendship points, not just the first one each day.",
                getValue: () => ModEntry.Config.CountMultipleSpouseKisses,
                setValue: v => ModEntry.Config.CountMultipleSpouseKisses = v);

            // ── Cheats & Limits ───────────────────────────────────────────────

            gmcm.AddSectionTitle(manifest, () => "Cheats & Limits");

            AddInt(gmcm, manifest, "Spouse max hearts",
                "Maximum heart level for married NPCs. Vanilla: 14. Supported up to: 20.",
                c => c.SpouseMaxHearts, (c, v) => c.SpouseMaxHearts = v, 14, 20, 14);

            gmcm.AddBoolOption(manifest,
                name:     () => "Blue Jazz cheat item",
                tooltip:  () => "Give an NPC Blue Jazz flowers to instantly grant a large friendship boost.",
                getValue: () => ModEntry.Config.EnableBlueJazzCheatItem,
                setValue: v => ModEntry.Config.EnableBlueJazzCheatItem = v);

            AddInt(gmcm, manifest, "Blue Jazz friendship grant",
                "Points granted when you give Blue Jazz as the cheat item. Default: 2500",
                c => c.BlueJazzFriendshipGrant, (c, v) => c.BlueJazzFriendshipGrant = v, 0, 5000, 2500);

            // ── Debug ─────────────────────────────────────────────────────────

            gmcm.AddSectionTitle(manifest, () => "Debug");

            gmcm.AddTextOption(manifest,
                name:    () => "Friendship logging",
                tooltip: () =>
                    "None: silent.\n" +
                    "Daily: logs overnight events (decay, penalties, bonuses).\n" +
                    "Immediate: logs everything in real time.",
                getValue: () => ModEntry.Config.FriendshipLogging,
                setValue: v => ModEntry.Config.FriendshipLogging = v,
                allowedValues: new[] { "None", "Daily", "Immediate" },
                formatAllowedValue: v => v switch
                {
                    "Daily"     => "Daily (overnight)",
                    "Immediate" => "Immediate (all)",
                    _           => "None"
                });

            // ── Per-NPC Customization ─────────────────────────────────────────

            gmcm.AddSectionTitle(manifest, () => "Per-NPC Customization");

            if (_npcListReady)
            {
                gmcm.AddParagraph(manifest, () =>
                    "Set a gain multiplier or starting hearts for any individual NPC.");
                gmcm.AddPageLink(manifest,
                    pageId:  "BF.PerNpc",
                    text:    () => "Per-NPC Settings →",
                    tooltip: () => "Open per-NPC gain multipliers and starting hearts.");
                gmcm.AddBoolOption(manifest,
                    name:     () => "Reset ALL NPCs to defaults",
                    tooltip:  () => "Clears every per-NPC multiplier and starting-hearts setting.",
                    getValue: () => false,
                    setValue: v =>
                    {
                        if (v)
                        {
                            ModEntry.Config.NpcFriendshipMultipliers.Clear();
                            ModEntry.Config.NpcBaseFriendshipHearts.Clear();
                        }
                    });
            }
            else
            {
                gmcm.AddParagraph(manifest, () =>
                    "Load a save first, then re-open this menu to configure individual NPC settings.");
            }

            // Sub-page must be registered after the main page options.
            if (_npcListReady)
                RegisterNpcPage(gmcm, manifest);
        }

        // ── NPC sub-page (registered after game data is available) ────────────

        private static void RegisterNpcPage(IGenericModConfigMenuApi gmcm, IManifest manifest)
        {
            var npcNames = FriendshipHelper.GetAllSocialNpcNames().OrderBy(n => n).ToArray();
            if (npcNames.Length == 0) return;

            gmcm.AddPage(manifest, "BF.PerNpc", () => "Per-NPC Settings");
            gmcm.AddParagraph(manifest, () =>
                "Gain multiplier: scales all friendship gains for that NPC (stacks with category multipliers). " +
                "Starting hearts: how many hearts they begin with on a brand-new save only.");

            foreach (var name in npcNames)
            {
                string npcName = name; // capture for closures
                gmcm.AddSectionTitle(manifest, () => npcName);

                gmcm.AddNumberOption(manifest,
                    name:        () => "Gain multiplier",
                    tooltip:     () => "0.50 = half, 1.00 = normal, 1.50 = +50%.",
                    getValue:    () => ModEntry.Config.GetNpcMultiplier(npcName),
                    setValue:    v  => ModEntry.Config.NpcFriendshipMultipliers[npcName] = Math.Clamp(v, 0.5f, 1.5f),
                    min: 0.5f, max: 1.5f, interval: 0.05f,
                    formatValue: v => v.ToString("0.00"));

                gmcm.AddNumberOption(manifest,
                    name:        () => "Starting hearts",
                    tooltip:     () => "Hearts at start of a new save. No effect on existing saves.",
                    getValue:    () => ModEntry.Config.GetNpcBaseHearts(npcName),
                    setValue:    v  => ModEntry.Config.NpcBaseFriendshipHearts[npcName] = (int)Math.Clamp(v, 0f, 2f),
                    min: 0f, max: 2f, interval: 1f,
                    formatValue: v => ((int)v).ToString());
            }
        }

        // ── Lazy NPC population ───────────────────────────────────────────────

        /// <summary>
        /// Called from SaveLoaded and DayStarted. Once game content is available
        /// it does a full GMCM Unregister + re-Register to inject the NPC dropdown.
        /// Does nothing after the first successful population.
        /// </summary>
        internal static void PopulateNpcDropdownIfNeeded()
        {
            if (_npcListReady || _manifest == null || _helper == null) return;

            var gmcm = _helper.ModRegistry.GetApi<IGenericModConfigMenuApi>(
                "spacechase0.GenericModConfigMenu");
            if (gmcm == null) return;

            // Verify game data is actually loaded before re-registering.
            var npcNames = FriendshipHelper.GetAllSocialNpcNames().ToList();
            if (npcNames.Count == 0) return;

            _npcListReady = true;
            gmcm.Unregister(_manifest);
            Register(_manifest, _helper, ModEntry.Config);

            ModEntry.SMonitor.Log(
                $"[AllinOneFriendship] GMCM NPC dropdown populated with {npcNames.Count} NPCs.",
                LogLevel.Debug);
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        /// <summary>Integer value using a text field — better than a slider for large ranges like 0-1000.</summary>
        private static void AddInt(IGenericModConfigMenuApi gmcm, IManifest manifest,
            string name, string tooltip,
            Func<ModConfig, int> get, Action<ModConfig, int> set,
            int min, int max, int defaultValue)
        {
            gmcm.AddTextOption(manifest,
                name:     () => name,
                tooltip:  () => $"{tooltip} (Default: {defaultValue}, range {min}-{max})",
                getValue: () => get(ModEntry.Config).ToString(),
                setValue: v =>
                {
                    if (int.TryParse(v, out var result))
                        set(ModEntry.Config, Math.Clamp(result, min, max));
                });
        }

        /// <summary>Float value using a number slider.</summary>
        private static void AddFloat(IGenericModConfigMenuApi gmcm, IManifest manifest,
            string name, string tooltip,
            Func<ModConfig, float> get, Action<ModConfig, float> set,
            float min, float max, float defaultValue, float interval = 0.05f)
        {
            gmcm.AddNumberOption(manifest,
                name:     () => name,
                tooltip:  () => $"{tooltip} (Default: {defaultValue})",
                getValue: () => get(ModEntry.Config),
                setValue: v => set(ModEntry.Config, Math.Clamp(v, min, max)),
                min: min, max: max, interval: interval);
        }

        /// <summary>Gain + loss multiplier pair for a category, both as number sliders.</summary>
        private static void AddCategoryMultipliers(IGenericModConfigMenuApi gmcm, IManifest manifest,
            string category,
            Func<ModConfig, float> gg, Action<ModConfig, float> sg,
            Func<ModConfig, float> gl, Action<ModConfig, float> sl)
        {
            gmcm.AddNumberOption(manifest,
                name:     () => $"{category} — gain",
                tooltip:  () => $"Multiplies all friendship gains for {category} NPCs. Default: 1.0.",
                getValue: () => gg(ModEntry.Config),
                setValue: v => sg(ModEntry.Config, Math.Clamp(v, 0f, 4f)),
                min: 0f, max: 4f, interval: 0.05f);

            gmcm.AddNumberOption(manifest,
                name:     () => $"{category} — loss",
                tooltip:  () => $"Multiplies all friendship losses for {category} NPCs. Default: 1.0.",
                getValue: () => gl(ModEntry.Config),
                setValue: v => sl(ModEntry.Config, Math.Clamp(v, 0f, 4f)),
                min: 0f, max: 4f, interval: 0.05f);
        }
    }
}
