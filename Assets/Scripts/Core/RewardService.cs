using System;
using System.Collections.Generic;

namespace Offgrid.Core
{
    /// <summary>Authoritative description of a finished match. Multiplayer hosts fill this from host-side state.</summary>
    public sealed class MatchResultInput
    {
        public string MatchId = "";
        public GameMode Mode = GameMode.Training;
        public int Difficulty;
        public bool Completed;
        public bool Won;
        public int Eliminations;
        public int Deaths;
        public int WavesCleared;
        public float DurationSeconds;
        public int Score;
        public string MissionId = "";
    }

    public sealed class RewardLine
    {
        public string Label = "";
        public int Coins;
        public int Xp;
        public TransactionType TxType = TransactionType.MatchComplete;
    }

    public sealed class CaseAward
    {
        public string CaseId = "";
        public int Count;
    }

    public sealed class MatchReward
    {
        public string MatchId = "";
        public bool Eligible;
        public string IneligibleReason = "";
        public bool AlreadyClaimed;
        public float Multiplier = 1f;
        public List<RewardLine> Lines = new List<RewardLine>();
        public List<CaseAward> Cases = new List<CaseAward>();
        public int TotalCoins;
        public int TotalXp;
    }

    public sealed class MatchClaimResult
    {
        public bool Success;
        public string Code = ResultCode.Ok;
        public string Message = "";
        public MatchReward Reward;
        public List<LevelUpEvent> LevelUps = new List<LevelUpEvent>();
        public List<AchievementDef> AchievementsUnlocked = new List<AchievementDef>();
        public int AchievementCoins;
        public List<string> CasesGranted = new List<string>();
    }

    /// <summary>
    /// Pure reward calculation. Every amount comes from EconomyConfig, so designers can rebalance without code changes.
    /// Elimination and wave rewards are capped, and the whole match is claimed under one idempotency key.
    /// </summary>
    public static class RewardCalculator
    {
        public static bool IsMultiplayerMode(GameMode mode)
        {
            return mode == GameMode.TeamDeathmatch || mode == GameMode.FreeForAll || mode == GameMode.CoopZombieSurvival
                || mode == GameMode.CoopMission || mode == GameMode.CaptureTheZone;
        }

        public static bool IsSurvivalMode(GameMode mode)
        {
            return mode == GameMode.Survival || mode == GameMode.DroneSurvival || mode == GameMode.CoopZombieSurvival;
        }

        public static string MatchRewardEventId(string matchId)
        {
            return "match:" + (matchId ?? "") + ":rewards";
        }

        public static MatchReward Calculate(MatchResultInput input, GameCatalog catalog, SaveData save = null)
        {
            var reward = new MatchReward();
            if (input == null || catalog == null) return reward;
            var config = catalog.Config;
            reward.MatchId = input.MatchId ?? "";
            int difficulty = (int)SaveValidator.Clamp(input.Difficulty, 0, 2);
            reward.Multiplier = config.DifficultyCoinMultipliers != null && difficulty < config.DifficultyCoinMultipliers.Length
                ? config.DifficultyCoinMultipliers[difficulty] : 1f;
            float xpMultiplier = config.DifficultyXpMultipliers != null && difficulty < config.DifficultyXpMultipliers.Length
                ? config.DifficultyXpMultipliers[difficulty] : 1f;

            if (save != null && EconomyService.IsEventProcessed(save, MatchRewardEventId(input.MatchId)))
            {
                reward.AlreadyClaimed = true;
                reward.IneligibleReason = "Rewards for this match were already claimed.";
                return reward;
            }
            if (string.IsNullOrEmpty(input.MatchId))
            {
                reward.IneligibleReason = "Match has no ID.";
                return reward;
            }
            if (!input.Completed)
            {
                reward.IneligibleReason = "Match was not completed.";
                return reward;
            }
            if (input.DurationSeconds < config.MinMatchSecondsForRewards)
            {
                reward.IneligibleReason = "Match was shorter than " + config.MinMatchSecondsForRewards + " seconds.";
                return reward;
            }
            reward.Eligible = true;

            var rawLines = new List<RewardLine>();
            int eliminations = Math.Max(0, input.Eliminations);
            int waves = Math.Max(0, input.WavesCleared);

            if (input.Mode == GameMode.Training)
            {
                int paidElims = Math.Min(eliminations, config.TrainingMaxPaidEliminations);
                if (paidElims > 0)
                    rawLines.Add(new RewardLine { Label = "Training eliminations (" + paidElims + ")", Xp = paidElims * config.TrainingXpPerElimination, TxType = TransactionType.BotElimination });
                if (config.TrainingXpOnComplete > 0)
                    rawLines.Add(new RewardLine { Label = "Training session complete", Xp = config.TrainingXpOnComplete });
                if (config.TrainingGrantsCoins)
                    rawLines.Add(new RewardLine { Label = "Match complete", Coins = config.MatchCompleteCoins });
                if (config.TrainingGrantsCase) reward.Cases.Add(new CaseAward { CaseId = GameDefaults.StandardCaseId, Count = 1 });
            }
            else
            {
                rawLines.Add(new RewardLine { Label = "Match complete", Coins = config.MatchCompleteCoins, Xp = config.MatchCompleteXp, TxType = TransactionType.MatchComplete });
                if (input.Won)
                    rawLines.Add(new RewardLine { Label = "Victory bonus", Coins = config.MatchWinCoins, Xp = config.MatchWinXp, TxType = TransactionType.MatchWin });

                int paidElims = Math.Min(eliminations, config.MaxPaidEliminationsPerMatch);
                if (paidElims > 0)
                    rawLines.Add(new RewardLine { Label = "Eliminations (" + paidElims + ")", Coins = paidElims * config.BotEliminationCoins, Xp = paidElims * config.BotEliminationXp, TxType = TransactionType.BotElimination });

                int paidWaves = Math.Min(waves, config.MaxPaidWavesPerMatch);
                if (paidWaves > 0)
                    rawLines.Add(new RewardLine { Label = "Waves survived (" + paidWaves + ")", Coins = paidWaves * config.WaveSurvivedCoins, Xp = paidWaves * config.WaveSurvivedXp, TxType = TransactionType.WaveSurvived });

                if (input.Mode == GameMode.Missions && input.Won)
                {
                    var mission = catalog.FindMission(input.MissionId);
                    int bonus = mission != null ? mission.BonusCoins : 0;
                    rawLines.Add(new RewardLine { Label = "Mission complete", Coins = config.MissionCompleteCoins + bonus, Xp = config.MissionCompleteXp, TxType = TransactionType.MissionComplete });
                }

                if (config.StandardCasePerCompletedMatch)
                    reward.Cases.Add(new CaseAward { CaseId = GameDefaults.StandardCaseId, Count = 1 });
                if (input.Mode == GameMode.Missions && input.Won && config.StandardCasePerMission > 0)
                    reward.Cases.Add(new CaseAward { CaseId = GameDefaults.StandardCaseId, Count = config.StandardCasePerMission });
            }

            // Apply difficulty multipliers per line so the breakdown always adds up to the total.
            int totalCoins = 0, totalXp = 0;
            for (int i = 0; i < rawLines.Count; i++)
            {
                var line = rawLines[i];
                line.Coins = (int)Math.Round(line.Coins * reward.Multiplier, MidpointRounding.AwayFromZero);
                line.Xp = (int)Math.Round(line.Xp * xpMultiplier, MidpointRounding.AwayFromZero);
                totalCoins += line.Coins;
                totalXp += line.Xp;
            }

            // Anti-farm caps become visible adjustment lines.
            if (totalCoins > config.MaxCoinsPerMatch)
            {
                int excess = config.MaxCoinsPerMatch - totalCoins;
                rawLines.Add(new RewardLine { Label = "Match coin cap", Coins = excess, TxType = TransactionType.Adjustment });
                totalCoins = config.MaxCoinsPerMatch;
            }
            if (totalXp > config.MaxXpPerMatch)
            {
                int excess = config.MaxXpPerMatch - totalXp;
                rawLines.Add(new RewardLine { Label = "Match XP cap", Xp = excess, TxType = TransactionType.Adjustment });
                totalXp = config.MaxXpPerMatch;
            }

            reward.Lines = rawLines;
            reward.TotalCoins = Math.Max(0, totalCoins);
            reward.TotalXp = Math.Max(0, totalXp);
            return reward;
        }
    }

    /// <summary>Applies rewards, statistics, daily challenge progress and achievements for a finished match.</summary>
    public static class RewardService
    {
        public static MatchClaimResult ClaimMatchRewards(SaveData save, MatchResultInput input, GameCatalog catalog, long nowUnix)
        {
            var result = new MatchClaimResult();
            if (save == null || input == null || catalog == null)
            {
                result.Code = ResultCode.Invalid;
                result.Message = "Invalid reward request.";
                return result;
            }
            var config = catalog.Config;
            var reward = RewardCalculator.Calculate(input, catalog, save);
            result.Reward = reward;
            if (reward.AlreadyClaimed)
            {
                result.Code = ResultCode.Duplicate;
                result.Message = "Rewards for this match were already claimed.";
                return result;
            }
            string eventId = RewardCalculator.MatchRewardEventId(input.MatchId);
            if (!EconomyService.MarkEventProcessed(save, eventId, config))
            {
                result.Code = ResultCode.Duplicate;
                result.Message = "Rewards for this match were already claimed.";
                return result;
            }

            // Coins: one transaction per income line. The running total stops at TotalCoins so the
            // anti-farm cap (shown as a negative adjustment line) is never bypassed.
            if (reward.Eligible)
            {
                int remainingCoins = reward.TotalCoins;
                for (int i = 0; i < reward.Lines.Count && remainingCoins > 0; i++)
                {
                    var line = reward.Lines[i];
                    if (line.Coins <= 0) continue;
                    int grant = Math.Min(line.Coins, remainingCoins);
                    EconomyService.GrantCoinsInternal(save, grant, line.TxType, line.Label, nowUnix, eventId);
                    remainingCoins -= grant;
                }
                if (reward.TotalXp > 0)
                {
                    result.LevelUps = ProgressionService.ApplyXp(save, reward.TotalXp, catalog, nowUnix);
                }
                for (int i = 0; i < reward.Cases.Count; i++)
                {
                    var award = reward.Cases[i];
                    for (int c = 0; c < award.Count; c++)
                    {
                        string caseEvent = "match:" + input.MatchId + ":case:" + award.CaseId + ":" + c;
                        if (CaseService.AddCase(save, award.CaseId, 1, caseEvent, catalog).Success)
                            result.CasesGranted.Add(award.CaseId);
                    }
                }
            }

            // Statistics count every completed match, even one too short for rewards.
            UpdateStats(save, input, reward.Eligible);

            // Daily challenge progress (only when the match actually paid out, so short matches cannot farm it).
            if (reward.Eligible)
            {
                DailyChallengeService.EnsureToday(save, catalog, nowUnix);
                DailyChallengeService.AddProgress(save, catalog, DailyMetric.Eliminations, Math.Max(0, input.Eliminations), nowUnix);
                DailyChallengeService.AddProgress(save, catalog, DailyMetric.MatchesCompleted, 1, nowUnix);
                DailyChallengeService.AddProgress(save, catalog, DailyMetric.WavesCleared, Math.Max(0, input.WavesCleared), nowUnix);
                DailyChallengeService.AddProgress(save, catalog, DailyMetric.Score, Math.Max(0, input.Score), nowUnix);
            }

            // Match history
            string firstCase = "";
            for (int i = 0; i < reward.Cases.Count; i++)
            {
                if (reward.Cases[i].Count > 0) { firstCase = reward.Cases[i].CaseId; break; }
            }
            save.MatchHistory.Add(new MatchRecord
            {
                MatchId = input.MatchId,
                Mode = input.Mode,
                Difficulty = (int)SaveValidator.Clamp(input.Difficulty, 0, 2),
                Completed = input.Completed,
                Won = input.Won,
                RewardsEligible = reward.Eligible,
                Score = Math.Max(0, input.Score),
                Eliminations = Math.Max(0, input.Eliminations),
                Deaths = Math.Max(0, input.Deaths),
                WavesCleared = Math.Max(0, input.WavesCleared),
                DurationSeconds = Math.Max(0f, input.DurationSeconds),
                CoinsEarned = reward.Eligible ? reward.TotalCoins : 0,
                XpEarned = reward.Eligible ? reward.TotalXp : 0,
                MissionId = input.MissionId ?? "",
                CaseAwarded = firstCase,
                UnixTime = nowUnix
            });

            var achievements = AchievementService.Refresh(save, catalog, nowUnix);
            result.AchievementsUnlocked = achievements.NewlyUnlocked;
            result.AchievementCoins = achievements.CoinsAwarded;
            EconomyService.TrimHistory(save, config);
            if (save.ProcessedEvents.Count > config.MaxRewardEventSlots)
                save.ProcessedEvents.RemoveRange(0, save.ProcessedEvents.Count - config.MaxRewardEventSlots);

            result.Success = true;
            result.Code = ResultCode.Ok;
            result.Message = reward.Eligible ? "Rewards claimed." : "Match recorded. " + reward.IneligibleReason;
            return result;
        }

        private static void UpdateStats(SaveData save, MatchResultInput input, bool rewardsEligible)
        {
            var stats = save.Stats;
            stats.MatchesPlayed++;
            if (input.Mode != GameMode.Training)
            {
                if (input.Won) stats.Wins++;
                else stats.Losses++;
            }
            stats.Eliminations += Math.Max(0, input.Eliminations);
            stats.Deaths += Math.Max(0, input.Deaths);
            stats.TotalScore += Math.Max(0, input.Score);
            stats.TotalWavesCleared += Math.Max(0, input.WavesCleared);
            stats.PlayTimeSeconds += Math.Max(0f, input.DurationSeconds);
            if (input.Mode == GameMode.Missions && input.Won) stats.MissionsCompleted++;
            if (RewardCalculator.IsSurvivalMode(input.Mode) && input.WavesCleared > stats.BestSurvivalWave)
                stats.BestSurvivalWave = Math.Max(0, input.WavesCleared);
            if (RewardCalculator.IsMultiplayerMode(input.Mode)) stats.MultiplayerMatches++;
        }
    }
}
