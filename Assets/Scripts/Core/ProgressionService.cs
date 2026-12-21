using System;
using System.Collections.Generic;

namespace Offgrid.Core
{
    public sealed class LevelUpEvent
    {
        public int NewLevel;
        public int CoinsAwarded;
        public string CaseAwarded = "";
        public string Title = "";
    }

    /// <summary>XP curve, level calculation and level-up milestone rewards.</summary>
    public static class ProgressionService
    {
        /// <summary>XP needed to move from <paramref name="level"/> to the next level.</summary>
        public static long XpToNextLevel(int level, EconomyConfig config)
        {
            if (config == null) config = new EconomyConfig();
            if (level < 1) level = 1;
            if (level >= config.MaxLevel) return 0;
            double raw = config.BaseXpPerLevel * Math.Pow(config.XpGrowth, level - 1);
            long value = (long)Math.Round(raw, MidpointRounding.AwayFromZero);
            return Math.Max(1, value);
        }

        /// <summary>Total XP needed to reach the given level. Level 1 requires 0.</summary>
        public static long TotalXpForLevel(int level, EconomyConfig config)
        {
            if (level <= 1) return 0;
            long total = 0;
            for (int l = 1; l < level; l++) total += XpToNextLevel(l, config);
            return total;
        }

        public static int LevelFromTotalXp(long totalXp, EconomyConfig config)
        {
            if (config == null) config = new EconomyConfig();
            if (totalXp < 0) totalXp = 0;
            int level = 1;
            long remaining = totalXp;
            while (level < config.MaxLevel)
            {
                long need = XpToNextLevel(level, config);
                if (remaining < need) break;
                remaining -= need;
                level++;
            }
            return level;
        }

        /// <summary>Fills level, XP inside the level, XP needed for the next level and 0..1 progress.</summary>
        public static float GetLevelProgress(long totalXp, EconomyConfig config, out int level, out long xpIntoLevel, out long xpForNext)
        {
            if (config == null) config = new EconomyConfig();
            if (totalXp < 0) totalXp = 0;
            level = 1;
            long remaining = totalXp;
            while (level < config.MaxLevel)
            {
                long need = XpToNextLevel(level, config);
                if (remaining < need) break;
                remaining -= need;
                level++;
            }
            xpIntoLevel = remaining;
            xpForNext = XpToNextLevel(level, config);
            if (level >= config.MaxLevel || xpForNext <= 0) return 1f;
            return SaveValidator.Clamp01((float)((double)xpIntoLevel / xpForNext));
        }

        public static int GetLevel(SaveData save, GameCatalog catalog)
        {
            if (save == null) return 1;
            return LevelFromTotalXp(save.Profile.TotalXp, catalog != null ? catalog.Config : null);
        }

        /// <summary>
        /// Adds XP and grants every newly reached level milestone exactly once.
        /// Idempotency for the XP itself is the caller's duty (match IDs, case open IDs).
        /// </summary>
        public static List<LevelUpEvent> ApplyXp(SaveData save, long amount, GameCatalog catalog, long nowUnix)
        {
            var events = new List<LevelUpEvent>();
            if (save == null || amount <= 0) return events;
            if (catalog == null) catalog = GameDefaults.CreateCatalog();
            var config = catalog.Config;
            int oldLevel = LevelFromTotalXp(save.Profile.TotalXp, config);
            save.Profile.TotalXp += amount;
            int newLevel = LevelFromTotalXp(save.Profile.TotalXp, config);
            for (int level = oldLevel + 1; level <= newLevel; level++)
            {
                var levelEvent = new LevelUpEvent { NewLevel = level };
                string key = "lvl:" + level;
                if (!save.ClaimedLevelRewards.Contains(key))
                {
                    save.ClaimedLevelRewards.Add(key);
                    var milestone = catalog.MilestoneForLevel(level);
                    if (milestone != null)
                    {
                        levelEvent.Title = milestone.Title;
                        if (milestone.RewardCoins > 0)
                        {
                            EconomyService.GrantCoinsInternal(save, milestone.RewardCoins, TransactionType.LevelUpReward,
                                "Level " + level + " reward", nowUnix, "lvl:" + level + ":coins");
                            levelEvent.CoinsAwarded = milestone.RewardCoins;
                        }
                        if (!string.IsNullOrEmpty(milestone.RewardCaseId))
                        {
                            var add = CaseService.AddCase(save, milestone.RewardCaseId, 1, "lvl:" + level + ":case", catalog);
                            if (add.Success) levelEvent.CaseAwarded = milestone.RewardCaseId;
                        }
                    }
                }
                events.Add(levelEvent);
            }
            return events;
        }

        public static string XpBarText(SaveData save, GameCatalog catalog)
        {
            int level;
            long into, next;
            GetLevelProgress(save.Profile.TotalXp, catalog.Config, out level, out into, out next);
            if (level >= catalog.Config.MaxLevel) return "MAX LEVEL";
            return into + " / " + next + " XP";
        }
    }
}
