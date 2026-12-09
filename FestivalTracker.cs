using System.Collections.Generic;
using StardewValley;

namespace AllinOneFriendship
{
    /// <summary>
    /// Knows which days in each season are festival days (vanilla + common modded dates).
    /// Used to award the festival attendance bonus on the morning after a festival.
    ///
    /// The bonus is applied in ModEntry.OnDayStarted by checking if *yesterday*
    /// was a festival day, because by the time DayStarted fires the location has
    /// already been reset to the farm.
    /// </summary>
    internal static class FestivalTracker
    {
        // season → set of day numbers that are festival days
        private static readonly Dictionary<string, HashSet<int>> FestivalDays = new()
        {
            { "spring", new HashSet<int> { 13, 24 } },   // Egg Festival (13), Flower Dance (24)
            { "summer", new HashSet<int> { 11, 28 } },   // Luau (11), Dance of the Moonlight Jellies (28)
            { "fall",   new HashSet<int> { 16, 27 } },   // Stardew Valley Fair (16), Spirit's Eve (27)
            { "winter", new HashSet<int> { 8, 25 } },    // Festival of Ice (8), Feast of the Winter Star (25)
        };

        /// <summary>
        /// Returns true if yesterday was a festival day.
        /// Handles season wrap-around (day 1 of a new season → check last day of previous).
        /// </summary>
        internal static bool WasYesterdayFestival()
        {
            int yesterday = Game1.dayOfMonth - 1;
            string season = Game1.currentSeason;

            if (yesterday <= 0)
            {
                // Wrap to last day of previous season
                yesterday = 28;
                season = PreviousSeason(Game1.currentSeason);
            }

            return FestivalDays.TryGetValue(season, out var days) && days.Contains(yesterday);
        }

        private static string PreviousSeason(string current) => current switch
        {
            "spring" => "winter",
            "summer" => "spring",
            "fall"   => "summer",
            "winter" => "fall",
            _        => "spring"
        };
    }
}
