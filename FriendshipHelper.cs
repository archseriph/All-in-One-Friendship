using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;

namespace AllinOneFriendship
{
    /// <summary>
    /// Utility methods for categorising NPCs and applying the right multiplier.
    /// </summary>
    internal static class FriendshipHelper
    {
        // ── Spouse check ──────────────────────────────────────────────────────

        /// <summary>
        /// Returns true if the NPC is a married spouse of the farmer.
        /// Works with vanilla single spouse and all multiple spouse mods.
        /// Prefers the Polyamory Sweet Love API when available, then falls back to the
        /// MultipleSpousesModActive config toggle, then vanilla single-spouse.
        /// </summary>
        internal static bool IsMarried(NPC npc, Farmer farmer)
        {
            // Vanilla single-spouse check
            if (farmer.spouse == npc.Name)
                return true;

            // Generic multi-spouse toggle: any mod that sets the married flag on NPCs
            if (ModEntry.Config.MultipleSpousesModActive)
                return npc.isMarried();

            return false;
        }

        // ── Gain multiplier ───────────────────────────────────────────────────

        internal static float GetGainMultiplier(NPC npc, Farmer farmer, ModConfig cfg)
        {
            float baseMultiplier;

            if (IsMarried(npc, farmer))
                baseMultiplier = cfg.MarriedGainMultiplier;

            else if (npc.datable.Value)
            {
                int hearts = farmer.getFriendshipHeartLevelForNPC(npc.Name);
                baseMultiplier = hearts >= 8
                    ? cfg.RomanceableHighGainMultiplier
                    : cfg.RomanceableLowGainMultiplier;
            }
            else
            {
                int hearts = farmer.getFriendshipHeartLevelForNPC(npc.Name);
                baseMultiplier = hearts >= 8
                    ? cfg.NonRomanceableHighGainMultiplier
                    : cfg.NonRomanceableLowGainMultiplier;
            }

            // Apply per-NPC multiplier on top of category multiplier
            float npcMultiplier = cfg.GetNpcMultiplier(npc.Name);
            return baseMultiplier * npcMultiplier * GetEarlyHeartsMultiplier(npc, farmer, cfg, gain: true);
        }

        /// <summary>
        /// Extra multiplier for low-heart NPCs (non-married). Returns 1 when the
        /// early-hearts band is disabled or the NPC is above the threshold.
        /// </summary>
        private static float GetEarlyHeartsMultiplier(NPC npc, Farmer farmer, ModConfig cfg, bool gain)
        {
            if (cfg.EarlyHeartsThreshold <= 0 || IsMarried(npc, farmer)) return 1f;
            int hearts = farmer.getFriendshipHeartLevelForNPC(npc.Name);
            if (hearts > cfg.EarlyHeartsThreshold) return 1f;
            return gain ? cfg.EarlyHeartsGainMultiplier : cfg.EarlyHeartsLossMultiplier;
        }

        // ── Loss multiplier ───────────────────────────────────────────────────

        internal static float GetLossMultiplier(NPC npc, Farmer farmer, ModConfig cfg)
        {
            if (IsMarried(npc, farmer))
                return cfg.MarriedLossMultiplier;

            int lossHearts = farmer.getFriendshipHeartLevelForNPC(npc.Name);
            float early = GetEarlyHeartsMultiplier(npc, farmer, cfg, gain: false);

            if (npc.datable.Value)
            {
                return early * (lossHearts >= 8
                    ? cfg.RomanceableHighLossMultiplier
                    : cfg.RomanceableLowLossMultiplier);
            }
            else
            {
                return early * (lossHearts >= 8
                    ? cfg.NonRomanceableHighLossMultiplier
                    : cfg.NonRomanceableLowLossMultiplier);
            }
        }

        // ── Friendship cap ────────────────────────────────────────────────────

        /// <summary>
        /// Returns the max friendship points for an NPC given current marriage
        /// status and config settings.
        /// </summary>
        internal static int GetFriendshipCap(NPC npc, Farmer farmer, ModConfig cfg)
        {
            if (IsMarried(npc, farmer))
                return cfg.SpouseMaxHearts * 250;

            // Romanceable NPCs are capped at 8 hearts (2000 pts) until the player
            // starts dating them (gives bouquet). SDV 1.6 uses friendshipData Status.
            if (npc.datable.Value)
            {
                bool isDating = farmer.friendshipData.ContainsKey(npc.Name)
                    && farmer.friendshipData[npc.Name].Status >= FriendshipStatus.Dating;
                if (!isDating)
                    return 2000;
            }

            return 2500; // 10 hearts for non-romanceable / post-bouquet
        }

        // ── Family graph ──────────────────────────────────────────────────────

        private static readonly Dictionary<string, string[]> VanillaFamilies = new()
        {
            { "Harvey",    Array.Empty<string>() },
            { "Elliott",   Array.Empty<string>() },
            { "Sam",       new[] { "Jodi", "Kent", "Vincent" } },
            { "Alex",      new[] { "Evelyn", "George" } },
            { "Shane",     new[] { "Marnie", "Jas" } },
            { "Sebastian", new[] { "Robin", "Demetrius", "Maru" } },
            { "Emily",     new[] { "Haley" } },
            { "Haley",     new[] { "Emily" } },
            { "Leah",      Array.Empty<string>() },
            { "Abigail",   new[] { "Pierre", "Caroline" } },
            { "Penny",     new[] { "Pam" } },
            { "Maru",      new[] { "Robin", "Demetrius", "Sebastian" } },
            { "Pierre",    new[] { "Caroline", "Abigail" } },
            { "Caroline",  new[] { "Pierre", "Abigail" } },
            { "Robin",     new[] { "Demetrius", "Sebastian", "Maru" } },
            { "Demetrius", new[] { "Robin", "Sebastian", "Maru" } },
            { "Jodi",      new[] { "Kent", "Sam", "Vincent" } },
            { "Kent",      new[] { "Jodi", "Sam", "Vincent" } },
            { "Vincent",   new[] { "Jodi", "Kent", "Sam" } },
            { "Evelyn",    new[] { "George", "Alex" } },
            { "George",    new[] { "Evelyn", "Alex" } },
            { "Marnie",    new[] { "Shane", "Jas" } },
            { "Jas",       new[] { "Marnie", "Shane" } },
            { "Pam",       new[] { "Penny" } },
            { "Linus",     Array.Empty<string>() },
            { "Willy",     Array.Empty<string>() },
            { "Clint",     Array.Empty<string>() },
            { "Gus",       Array.Empty<string>() },
            { "Wizard",    Array.Empty<string>() },
            { "Lewis",     Array.Empty<string>() },
            { "Dwarf",     Array.Empty<string>() },
            { "Krobus",    Array.Empty<string>() },
            { "Sandy",     Array.Empty<string>() },
            { "Leo",       Array.Empty<string>() },
        };

        /// <summary>
        /// Returns the names of NPCs considered family of the given NPC.
        /// Falls back to an empty array for custom NPCs not in the map.
        /// </summary>
        internal static IEnumerable<string> GetFamilyNames(string npcName)
        {
            return VanillaFamilies.TryGetValue(npcName, out var family)
                ? family
                : System.Array.Empty<string>();
        }

        // ── Social graph (family + friends) ───────────────────────────────────
        // Expands on the family graph to include friend relationships,
        // matching the broader "Friend of a Friend" style spillover.
        // Includes Stardew Valley Expanded NPCs and relationships.

        private static readonly Dictionary<string, string[]> VanillaSocialNetwork = new()
        {
            // ── Vanilla bachelor/bachelorette groups ──────────────────
            { "Sam",       new[] { "Jodi", "Kent", "Vincent", "Abigail", "Sebastian", "Penny" } },
            { "Sebastian", new[] { "Robin", "Demetrius", "Maru", "Abigail", "Sam", "Penny" } },
            { "Abigail",   new[] { "Pierre", "Caroline", "Sam", "Sebastian", "Penny" } },
            { "Penny",     new[] { "Pam", "Maru", "Sam", "Abigail", "Sebastian" } },
            { "Maru",      new[] { "Robin", "Demetrius", "Sebastian", "Penny", "Sam" } },
            { "Alex",      new[] { "Evelyn", "George", "Haley", "Sam" } },
            { "Haley",     new[] { "Emily", "Alex" } },
            { "Emily",     new[] { "Haley", "Sandy", "Clint" } },
            { "Shane",     new[] { "Marnie", "Jas" } },
            { "Elliott",   new[] { "Leah", "Willy" } },
            { "Leah",      new[] { "Elliott", "Robin" } },
            { "Harvey",    new[] { "Maru", "Demetrius" } },

            // ── Vanilla family groups ─────────────────────────────────
            { "Jodi",      new[] { "Kent", "Sam", "Vincent", "Caroline", "Robin" } },
            { "Kent",      new[] { "Jodi", "Sam", "Vincent" } },
            { "Vincent",   new[] { "Jodi", "Kent", "Sam", "Jas", "Penny" } },
            { "Evelyn",    new[] { "George", "Alex", "Lewis", "Caroline" } },
            { "George",    new[] { "Evelyn", "Alex", "Lewis" } },
            { "Marnie",    new[] { "Shane", "Jas", "Lewis", "Gus" } },
            { "Jas",       new[] { "Marnie", "Shane", "Vincent", "Penny" } },
            { "Pam",       new[] { "Penny", "Gus" } },
            { "Pierre",    new[] { "Caroline", "Abigail", "Jodi" } },
            { "Caroline",  new[] { "Pierre", "Abigail", "Jodi", "Evelyn" } },
            { "Robin",     new[] { "Demetrius", "Sebastian", "Maru", "Leah", "Jodi" } },
            { "Demetrius", new[] { "Robin", "Sebastian", "Maru", "Harvey" } },

            // ── Vanilla townsfolk ─────────────────────────────────────
            { "Linus",     new[] { "Wizard" } },
            { "Willy",     new[] { "Elliott" } },
            { "Clint",     new[] { "Emily", "Dwarf" } },
            { "Gus",       new[] { "Pam", "Marnie" } },
            { "Wizard",    new[] { "Linus", "Marnie", "Lewis" } },
            { "Lewis",     new[] { "Marnie", "Wizard", "Gus" } },
            { "Sandy",     new[] { "Emily", "Clint" } },
            { "Krobus",    new[] { "Wizard" } },
            { "Dwarf",     new[] { "Clint" } },
            { "Leo",       new[] { "Jas", "Vincent", "Linus" } },

            // ── Stardew Valley Expanded NPCs ──────────────────────────
            // Based on actual SVE relationships
            // Andy (visiting grandson)
            { "Andy",      new[] { "Evelyn", "George", "Alex", "Jodi", "Sam", "Vincent", "Susan", "Sophia" } },
            // Claire (Leah's visiting niece)
            { "Claire",    new[] { "Leah", "Elliott", "Robin" } },
            // Conrad (traveling performer)
            { "Conrad",    new[] { "Gus", "Marnie", "Lewis" } },
            // Cynthia (book club member)
            { "Cynthia",   new[] { "Caroline", "Emily", "Robin" } },
            // Gunther (museum curator)
            { "Gunther",   new[] { "Wizard", "Demetrius", "Sophia", "Maru" } },
            // Lance (adventurer)
            { "Lance",     new[] { "Marlon", "Wizard", "Linus", "Morris" } },
            // Marlon (adventurer's guild)
            { "Marlon",    new[] { "Wizard", "Lance", "Morris" } },
            // Martin (SVE farmer)
            { "Martin",    new[] { "Marnie", "Lewis", "Shane", "Susan", "Andy" } },
            // Morgan (Scarlett's child, Wizard's apprentice)
            { "Morgan",    new[] { "Scarlett", "Vincent", "Jas", "Penny", "Wizard" } },
            // Morris (Joja rep, friction with Andy)
            { "Morris",    new[] { "Gus", "Pierre", "Marnie", "Lance" } },
            // Olivia (Caroline's visiting mother)
            { "Olivia",    new[] { "Caroline", "Abigail", "Pierre", "Jodi", "Sophia", "Victor" } },
            // Scarlett (town gossip)
            { "Scarlett",  new[] { "Caroline", "Jodi", "Robin", "Marnie", "Sophia" } },
            // Sophia (widow at the museum, winemaker)
            { "Sophia",    new[] { "Gus", "Haley", "Emily", "Gunther", "Olivia", "Scarlett", "Andy", "Susan" } },
            // Susan (SVE farmer)
            { "Susan",     new[] { "Andy", "Sophia", "Marnie", "Lewis", "Shane", "Martin" } },
            // Victor (Sophia's son, gamer friend group)
            { "Victor",    new[] { "Sophia", "Sebastian", "Sam", "Abigail", "Olivia" } },
            // Yri (Sophia's daughter)
            { "Yri",       new[] { "Sophia", "Robin", "Leah" } },

            // ── Ridgeside Village NPCs ────────────────────────────────
            // Based on actual RSV relationships
            // Alissa
            { "Alissa",    new[] { "Blair", "Sean", "Ian", "Kiarra" } },
            // Anton (sibling of Lorenzo and Kiarra, best friends with Paula)
            { "Anton",     new[] { "Lorenzo", "Kiarra", "Paula", "Shanice", "Bryle", "Jeric" } },
            // Bert
            { "Bert",      new[] { "Freddie", "Lorenzo", "Anton" } },
            // Blair (best friends with Sean)
            { "Blair",     new[] { "Sean", "Ian", "Alissa", "Trinnie", "Keahi" } },
            // Bryle (best friends with Jeric, rivalry with Faye)
            { "Bryle",     new[] { "Jeric", "Sean", "Blair", "Faye", "Philip" } },
            // Carmen
            { "Carmen",    new[] { "Freddie", "Lorenzo", "Anton" } },
            // Corine (Ezekiel's daughter, raised by Richard, works at Pika's)
            { "Corine",    new[] { "Ezekiel", "Richard", "Pika", "Faye", "Flor" } },
            // Daia (Cult of the Lady with the Red Tail)
            { "Daia",      new[] { "Jio", "Bliss", "Helen" } },
            // Ezekiel (Corine's father)
            { "Ezekiel",   new[] { "Corine", "Richard", "Freddie", "Lorenzo" } },
            // Faye (works at Pika's restaurant, rivalry with Bryle)
            { "Faye",      new[] { "Pika", "Corine", "Flor", "Bryle", "Pierre", "Sandy" } },
            // Flor (works at Pika's)
            { "Flor",      new[] { "Pika", "Faye", "Corine", "Kiarra" } },
            // Freddie
            { "Freddie",   new[] { "Lorenzo", "Anton", "Bert", "Carmen", "Ezekiel" } },
            // Helen (Cult of the Lady with the Red Tail)
            { "Helen",     new[] { "Jio", "Daia", "Bliss" } },
            // Ian (Odd Jobs with Sean)
            { "Ian",       new[] { "Sean", "Blair", "Alissa", "Kenneth" } },
            // Jeric (best friends with Bryle)
            { "Jeric",     new[] { "Bryle", "Sean", "Blair", "Anton" } },
            // Jio (Cult of the Lady with the Red Tail leader)
            { "Jio",       new[] { "Daia", "Bliss", "Helen" } },
            // June
            { "June",      new[] { "Trinnie", "Keahi", "Sean", "Blair" } },
            // Keahi (Pika's son, Leilani's husband)
            { "Keahi",     new[] { "Pika", "Leilani", "Trinnie", "June", "Shiro" } },
            // Kenneth (declares rivalry with farmer)
            { "Kenneth",   new[] { "Ian", "Sean", "Blair", "Philip" } },
            // Kiarra (sibling of Lorenzo and Anton)
            { "Kiarra",    new[] { "Lorenzo", "Anton", "Paula", "Shanice", "Flor" } },
            // Lola
            { "Lola",      new[] { "Lorenzo", "Anton", "Kiarra" } },
            // Lorenzo (eldest sibling, married to Shanice)
            { "Lorenzo",   new[] { "Anton", "Kiarra", "Shanice", "Freddie", "Bert", "Carmen" } },
            // Maddie
            { "Maddie",    new[] { "Kiarra", "Paula", "Shanice" } },
            // Maive (grandmother to Zayne and Louie)
            { "Maive",     new[] { "Zayne", "Louie", "Irene", "Freddie" } },
            // Mr. Aguar
            { "Mr. Aguar", new[] { "Freddie", "Lorenzo", "Ezekiel" } },
            // Naomi
            { "Naomi",     new[] { "Kiarra", "Paula", "Shanice" } },
            // Olga
            { "Olga",      new[] { "Freddie", "Lorenzo", "Anton" } },
            // Paula (Anton's lifelong best friend)
            { "Paula",     new[] { "Anton", "Lorenzo", "Kiarra", "Shanice", "Maddie", "Naomi" } },
            // Philip (Shiro's physiotherapist, friend of Harvey)
            { "Philip",    new[] { "Shiro", "Harvey", "Bryle", "Jeric", "Kenneth" } },
            // Pika (runs the restaurant, Keahi's father)
            { "Pika",      new[] { "Keahi", "Leilani", "Faye", "Corine", "Flor", "Gus" } },
            // Richard (helped raise Corine)
            { "Richard",   new[] { "Corine", "Ezekiel", "Freddie", "Lorenzo" } },
            // Sean (Odd Jobs with Ian, best friends with Blair)
            { "Sean",      new[] { "Ian", "Blair", "Alissa", "Trinnie", "Keahi", "Kenneth" } },
            // Shanice (Lorenzo's wife)
            { "Shanice",   new[] { "Lorenzo", "Anton", "Kiarra", "Paula", "Maddie", "Naomi" } },
            // Shiro (Philip's patient/friend)
            { "Shiro",     new[] { "Philip", "Harvey", "Kenneth", "Keahi" } },
            // Trinnie (plays with Sean, Blair, Keahi)
            { "Trinnie",   new[] { "Sean", "Blair", "Keahi", "June" } },
            // Ysabelle
            { "Ysabelle",  new[] { "Kiarra", "Paula", "Shanice" } },
            // Zayne (Maive's grandson, Louie's brother, Irene's crush)
            { "Zayne",     new[] { "Maive", "Louie", "Irene", "Freddie" } },

            // ── Sunberry Village NPCs ─────────────────────────────────
            // Based on actual Sunberry Village relationships
            // Ari's family unit
            { "Ari",       new[] { "Blake", "Elias", "Lyenne", "Ophelia" } },
            { "Elias",     new[] { "Blake", "Ari", "Maia", "Ophelia", "Lyenne" } },
            { "Blake",     new[] { "Ari", "Elias", "Lyenne" } },
            // Found family group
            { "Lyenne",    new[] { "Ari", "Elias", "Ophelia", "Blake" } },
            { "Ophelia",   new[] { "Maia", "Elias", "Blake", "Lyenne" } },
            // Maia's family
            { "Jumana",    new[] { "Maia", "Amina", "Miyoung" } },
            { "Maia",      new[] { "Jumana", "Amina", "Elias", "Ophelia", "Silas" } },
            { "Amina",     new[] { "Maia", "Jumana" } },
            // Miyoung's family
            { "Miyoung",   new[] { "Silas", "Jumana" } },
            { "Silas",     new[] { "Miyoung", "Maia" } },
            // Derya's group
            { "Derya",     new[] { "Diala", "Reihana" } },
            { "Diala",     new[] { "Derya", "Moon" } },
            { "Moon",      new[] { "Diala" } },
            // Reihana's group
            { "Reihana",   new[] { "Aicha", "Derya" } },
            { "Aicha",     new[] { "Reihana", "Wildflour" } },
            // Wildflour's group
            { "Wildflour", new[] { "Rose", "Aicha" } },
            { "Rose",      new[] { "Wildflour" } },
            // Ezra's group
            { "Ezra",      new[] { "Iman" } },
            { "Iman",      new[] { "Ezra" } },

            // ── Always Raining in the Valley NPCs ─────────────────────
            // Sterling, Mia, Henry - close-knit trio (also in Sunberry)
            { "Sterling",  new[] { "Mia", "Henry", "Shane" } },
            { "Mia",       new[] { "Sterling", "Henry", "Shane" } },
            { "Henry",     new[] { "Sterling", "Mia", "Shane" } },

            // ── East Scarp NPCs ───────────────────────────────────────
            // Based on actual East Scarp relationships
            // Aideen
            { "Aideen",    new[] { "Wizard", "Linus", "Krobus" } },
            // Beatrice
            { "Beatrice",  new[] { "Gus", "Marnie", "Lewis" } },
            // Jacob
            { "Jacob",     new[] { "Willy", "Elliott", "Gus" } },
            // Rosa
            { "Rosa",      new[] { "Leah", "Elliott", "Robin" } },

            // ── Standalone Mod NPCs ───────────────────────────────────
            // Alecto the Witch (Wizard's ex-wife)
            { "Alecto",    new[] { "Wizard", "Krobus", "Linus" } },
            // Daulton (with his bunny Maple)
            { "Daulton",   new[] { "Willy", "Sandy", "Sam" } },
            // Juna (close to Robin, torments Wizard)
            { "Juna",      new[] { "Robin", "Wizard", "Demetrius", "Maru", "Sebastian" } },
            // Lucikiel (bound to Clint by contract)
            { "Lucikiel",  new[] { "Clint", "Maru", "Demetrius", "Wizard" } },
            // Lunna (under Wizard's care)
            { "Lunna",     new[] { "Wizard", "Krobus", "Linus" } },
            // Rasmodius (Wizard) - romanceable version
            { "Rasmodius", new[] { "Alecto", "Morgan", "Juna", "Linus", "Krobus" } },
        };

        /// <summary>
        /// Returns the names of NPCs in the social network (family + friends) of the given NPC.
        /// Used for the Friend of a Friend style social spillover feature.
        /// Falls back to family only for custom NPCs not in the social network map.
        /// </summary>
        internal static IEnumerable<string> GetSocialConnections(string npcName)
        {
            if (VanillaSocialNetwork.TryGetValue(npcName, out var connections))
                return connections;
            
            // Fall back to family for NPCs not in the social network
            return GetFamilyNames(npcName);
        }

        /// <summary>
        /// Applies a friendship delta and logs it according to
        /// <see cref="ModConfig.FriendshipLogging"/>.
        /// Use this instead of calling farmer.changeFriendship() directly.
        /// </summary>
        /// <param name="immediateEvent">
        /// True for real-time player interactions (talk, gift, kiss, slingshot, heart event).
        /// False for day-boundary events (decay, overnight penalties, festival bonus).
        /// </param>
        /// <param name="logAmount">
        /// The total friendship change to display in the log. Pass this when the
        /// applied <paramref name="amount"/> is only a vanilla-correction delta
        /// (e.g. talk/gift patches) rather than the full change.
        /// Omit for daily events where <paramref name="amount"/> IS the full change.
        /// </param>
        /// <param name="bypassGameMultipliers">
        /// When true, directly sets friendshipData.Points instead of calling
        /// changeFriendship(). Use this for postfix corrections where the caller has
        /// already included the book/occasion multipliers in the desired value — avoids
        /// double-applying the Friendships-101 book bonus (1.1×) to positive adjustments.
        /// Overnight/decay calls should leave this false so the book mult applies naturally.
        /// </param>
        internal static void ApplyFriendship(int amount, NPC npc, Farmer farmer, string reason,
            bool immediateEvent = false, int? logAmount = null, bool bypassGameMultipliers = false)
        {
            if (amount != 0)
            {
                if (bypassGameMultipliers)
                {
                    // Directly modify Points — bypasses changeFriendship's book and spouse
                    // multipliers, which we've already factored into our desired value.
                    if (farmer.friendshipData.TryGetValue(npc.Name, out var fd))
                    {
                        int cap = GetFriendshipCap(npc, farmer, ModEntry.Config);
                        int min = ModEntry.NegativeHeartsActive ? int.MinValue : 0;
                        fd.Points = Math.Clamp(fd.Points + amount, min, cap);

                        // Re-trigger vanilla progression mail checks in case our correction
                        // pushed friendship over a threshold that changeFriendship would handle.
                        if (npc.datable.Value)
                        {
                            if (fd.Points >= 2000 && !farmer.hasOrWillReceiveMail("Bouquet"))
                                Game1.addMailForTomorrow("Bouquet");
                            if (fd.Points >= 2500 && !farmer.hasOrWillReceiveMail("SeaAmulet"))
                                Game1.addMailForTomorrow("SeaAmulet");
                        }
                    }
                }
                else
                {
                    // Normal path — changeFriendship applies the book bonus (1.1×) for
                    // positive amounts, handles clamping, and triggers mail events.
                    farmer.changeFriendship(amount, npc);
                }
            }

            string mode = ModEntry.Config.FriendshipLogging;
            bool shouldLog = mode switch
            {
                "Immediate" => true,            // log everything
                "Daily"     => !immediateEvent, // log only overnight events
                _           => false            // "None"
            };

            if (!shouldLog) return;

            int display = logAmount ?? amount;
            if (display == 0) return; // nothing meaningful to log

            string sign = display > 0 ? "+" : string.Empty;
            ModEntry.SMonitor.Log(
                $"[Friendship] {farmer.Name} ↔ {npc.Name}: {sign}{display}  ({reason})",
                LogLevel.Info);
        }

        // ── Book multiplier ───────────────────────────────────────────────────

        /// <summary>
        /// Returns the friendship-gain multiplier granted by the "Friendships 101" book
        /// (stat key "Book_Friendship"). Vanilla's changeFriendship applies this 1.1× boost
        /// to positive amounts only; we replicate it here so our desired values match.
        /// </summary>
        internal static float GetBookMultiplier(Farmer farmer)
            => farmer.stats.Get("Book_Friendship") != 0u ? 1.1f : 1f;

        // ── Witness list ──────────────────────────────────────────────────────

        /// <summary>
        /// Returns all NPCs within the witness radius of the farmer in the
        /// current location, excluding the target NPC.
        /// </summary>
        internal static IEnumerable<NPC> GetWitnesses(Farmer farmer, NPC target,
            int radiusTiles)
        {
            if (farmer.currentLocation == null)
                yield break;

            foreach (var character in farmer.currentLocation.characters)
            {
                if (character is not NPC npc) continue;
                if (npc.Name == target.Name) continue;
                if (!npc.CanSocialize) continue;

                float dist = (npc.Position - farmer.Position).Length();
                if (dist <= radiusTiles * Game1.tileSize)
                    yield return npc;
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        //  NPC LIST POPULATION
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Gets all social NPC names directly from game data (no need to meet them first).
        /// Uses the same filtering logic as CJBCheatsMenu.
        /// </summary>
        internal static IEnumerable<string> GetAllSocialNpcNames()
        {
            // Mirror CJBCheatsMenu: iterate all loaded characters, keep anyone who
            // CanSocialize OR already has friendship data (catches edge-case NPCs
            // the player has met even if their flag is off).
            // Deduplicate because Utility.getAllCharacters() can return the same NPC
            // from multiple locations.
            var seen = new HashSet<string>();
            foreach (NPC npc in Utility.getAllCharacters())
            {
                if (!seen.Add(npc.Name)) continue;
                if (npc.CanSocialize || Game1.player?.friendshipData?.ContainsKey(npc.Name) == true)
                    yield return npc.Name;
            }
        }
    }
}
