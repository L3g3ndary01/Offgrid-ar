using System;
using System.Collections.Generic;

namespace Offgrid.Core
{
    public sealed class AchievementRefreshResult
    {
        public List<AchievementDef> NewlyUnlocked = new List<AchievementDef>();
        public int CoinsAwarded;
    }

    /// <summary>Updates achievement progress from profile statistics and pays each reward once.</summary>
    public static class AchievementService
    {
        public static AchievementState GetState(SaveData save, string achievementId)
        {
            if (save == null) return null;
            for (int i = 0; i < save.Achievements.Count; i++)
            {
                if (save.Achievements[i] != null && save.Achievements[i].Id == achievementId) return save.Achievements[i];
            }
            return null;
        }

        public static bool IsUnlocked(SaveData save, string achievementId)
        {
            var state = GetState(save, achievementId);
            return state != null && state.Unlocked;
        }

        public static float GetMetricValue(SaveData save, GameCatalog catalog, AchievementMetric metric)
        {
            if (save == null) return 0f;
            switch (metric)
            {
                case AchievementMetric.Eliminations: return save.Stats.Eliminations;
                case AchievementMetric.MatchesPlayed: return save.Stats.MatchesPlayed;
                case AchievementMetric.Wins: return save.Stats.Wins;
                case AchievementMetric.MissionsCompleted: return save.Stats.MissionsCompleted;
                case AchievementMetric.CasesOpened: return save.Stats.CasesOpened;
                case AchievementMetric.BestSurvivalWave: return save.Stats.BestSurvivalWave;
                case AchievementMetric.WeaponsOwned: return save.Inventory.OwnedWeapons.Count;
                case AchievementMetric.TotalCoinsEarned: return save.Wallet.TotalCoinsEarned;
                case AchievementMetric.TotalScore: return save.Stats.TotalScore;
            }
            return 0f;
        }

        public static AchievementRefreshResult Refresh(SaveData save, GameCatalog catalog, long nowUnix)
        {
            var result = new AchievementRefreshResult();
            if (save == null || catalog == null) return result;

            // Up to three passes: paying a coin reward can raise TotalCoinsEarned and unlock another achievement.
            for (int pass = 0; pass < 3; pass++)
            {
                bool unlockedAny = false;
                for (int i = 0; i < catalog.Achievements.Count; i++)
                {
                    var def = catalog.Achievements[i];
                    var state = GetState(save, def.Id);
                    if (state == null)
                    {
                        state = new AchievementState { Id = def.Id };
                        save.Achievements.Add(state);
                    }
                    float value = GetMetricValue(save, catalog, def.Metric);
                    if (value > state.Progress) state.Progress = value;
                    if (state.Unlocked) continue;
                    if (value + 0.0001f < def.Target) continue;

                    state.Unlocked = true;
                    state.UnlockedAtUnix = nowUnix;
                    state.Progress = Math.Max(state.Progress, def.Target);
                    result.NewlyUnlocked.Add(def);
                    unlockedAny = true;

                    if (def.RewardCoins > 0)
                    {
                        string key = "ach:" + def.Id + ":coins";
                        if (!save.ProcessedEvents.Contains(key))
                        {
                            EconomyService.GrantCoinsInternal(save, def.RewardCoins, TransactionType.Achievement,
                                "Achievement: " + def.DisplayName, nowUnix, key);
                            EconomyService.MarkEventProcessed(save, key, catalog.Config);
                            result.CoinsAwarded += def.RewardCoins;
                        }
                    }
                    if (!string.IsNullOrEmpty(def.RewardCaseId))
                    {
                        CaseService.AddCase(save, def.RewardCaseId, 1, "ach:" + def.Id + ":case", catalog);
                    }
                }
                if (!unlockedAny) break;
            }
            return result;
        }
    }
}
