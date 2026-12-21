using System;
using System.Collections.Generic;
using System.Globalization;

namespace Offgrid.Core
{
    /// <summary>Offline daily challenge. One challenge per UTC day, claimable once, based on the device clock.</summary>
    public static class DailyChallengeService
    {
        public static string DateKey(long unixSeconds)
        {
            return DateTimeOffset.FromUnixTimeSeconds(unixSeconds).UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static DailyChallengeDef GetTodayDef(SaveData save, GameCatalog catalog)
        {
            if (save == null || catalog == null) return null;
            return catalog.FindDaily(save.DailyChallenge.ChallengeId);
        }

        /// <summary>Rolls a new challenge when the stored one belongs to another day. Returns true when rolled.</summary>
        public static bool EnsureToday(SaveData save, GameCatalog catalog, long nowUnix)
        {
            if (save == null || catalog == null || catalog.DailyChallenges.Count == 0) return false;
            string today = DateKey(nowUnix);
            if (save.DailyChallenge.DateKey == today && catalog.FindDaily(save.DailyChallenge.ChallengeId) != null)
                return false;

            uint hash = Fnv1a(today);
            int index = (int)(hash % (uint)catalog.DailyChallenges.Count);
            var def = catalog.DailyChallenges[index];
            save.DailyChallenge.DateKey = today;
            save.DailyChallenge.ChallengeId = def.Id;
            save.DailyChallenge.Goal = def.Goal;
            save.DailyChallenge.Progress = 0f;
            save.DailyChallenge.Claimed = false;
            save.DailyChallenge.RewardCoins = catalog.Config.DailyChallengeCoins;
            save.DailyChallenge.RewardXp = catalog.Config.DailyChallengeXp;
            return true;
        }

        public static void AddProgress(SaveData save, GameCatalog catalog, DailyMetric metric, float amount, long nowUnix)
        {
            if (save == null || catalog == null || amount <= 0f) return;
            EnsureToday(save, catalog, nowUnix);
            var def = catalog.FindDaily(save.DailyChallenge.ChallengeId);
            if (def == null || save.DailyChallenge.Claimed) return;
            if (def.Metric != metric) return;
            save.DailyChallenge.Goal = def.Goal;
            save.DailyChallenge.Progress = Math.Min(def.Goal, save.DailyChallenge.Progress + amount);
        }

        public static bool CanClaim(SaveData save, GameCatalog catalog, long nowUnix)
        {
            if (save == null || catalog == null) return false;
            EnsureToday(save, catalog, nowUnix);
            var def = catalog.FindDaily(save.DailyChallenge.ChallengeId);
            if (def == null || save.DailyChallenge.Claimed) return false;
            return save.DailyChallenge.Progress + 0.0001f >= def.Goal;
        }

        public static OperationResult TryClaim(SaveData save, GameCatalog catalog, long nowUnix)
        {
            if (save == null || catalog == null) return OperationResult.Fail(ResultCode.Invalid, "No save data.");
            EnsureToday(save, catalog, nowUnix);
            var def = catalog.FindDaily(save.DailyChallenge.ChallengeId);
            if (def == null) return OperationResult.Fail(ResultCode.NotFound, "No daily challenge available.");
            if (save.DailyChallenge.Claimed) return OperationResult.Fail(ResultCode.Duplicate, "Daily challenge already claimed.");
            if (save.DailyChallenge.Progress + 0.0001f < def.Goal)
                return OperationResult.Fail(ResultCode.NotEligible, "Daily challenge is not complete yet.");

            string eventId = "daily:" + save.DailyChallenge.DateKey + ":" + def.Id;
            if (!EconomyService.MarkEventProcessed(save, eventId, catalog.Config))
                return OperationResult.Fail(ResultCode.Duplicate, "Daily challenge already claimed.");

            int coins = save.DailyChallenge.RewardCoins > 0 ? save.DailyChallenge.RewardCoins : catalog.Config.DailyChallengeCoins;
            int xp = save.DailyChallenge.RewardXp > 0 ? save.DailyChallenge.RewardXp : catalog.Config.DailyChallengeXp;
            EconomyService.GrantCoinsInternal(save, coins, TransactionType.DailyChallenge, "Daily challenge: " + def.Title, nowUnix, eventId);
            ProgressionService.ApplyXp(save, xp, catalog, nowUnix);
            save.DailyChallenge.Claimed = true;
            AchievementService.Refresh(save, catalog, nowUnix);
            return OperationResult.Ok("Daily challenge claimed: +" + coins + " coins, +" + xp + " XP");
        }

        private static uint Fnv1a(string text)
        {
            uint hash = 2166136261u;
            for (int i = 0; i < text.Length; i++)
            {
                hash ^= text[i];
                hash *= 16777619u;
            }
            return hash;
        }
    }
}
