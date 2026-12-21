using System;
using System.Collections.Generic;

namespace Offgrid.Core
{
    /// <summary>Static definition of one weapon. Mirrored by WeaponDefinition ScriptableObject in Unity.</summary>
    [Serializable]
    public sealed class WeaponDef
    {
        public string Id = "";
        public string DisplayName = "";
        public string Description = "";
        public WeaponCategory Category;
        public WeaponRarity Rarity;

        // Economy / unlock
        public int Price;
        public int UnlockLevel = 1;
        public bool OwnedByDefault;
        /// <summary>0 = not dropped by cases. 1 = standard pool, 2 = rare pool, 3 = elite pool.</summary>
        public int CasePoolTier;
        /// <summary>Coins given when a case rolls this weapon while it is already owned.</summary>
        public int DuplicateCompensation;

        // Combat
        public float Damage = 10f;
        /// <summary>Shots per second.</summary>
        public float FireRate = 1f;
        public int Pellets = 1;
        public bool Automatic;
        public float Range = 50f;
        public float FalloffStart = 20f;
        public float MinDamageMultiplier = 0.5f;
        public int MagazineSize = 10;
        public int ReserveAmmo = 50;
        public float ReloadTime = 1.5f;
        /// <summary>Base cone half-angle in degrees at hip.</summary>
        public float SpreadDegrees = 1f;
        public float RecoilKick = 1f;
        public float RecoilRecovery = 8f;
        public float AimSensitivityScale = 1f;

        // Presentation
        public string ModelStyle = "rifle";
        public string PrimaryColorHex = "#3A4250";
        public string AccentColorHex = "#2F8CFF";

        public float DamagePerSecond
        {
            get { return Damage * Pellets * FireRate; }
        }
    }

    [Serializable]
    public sealed class EnemyDef
    {
        public string Id = "";
        public string DisplayName = "";
        public EnemyType Type;
        public float MaxHealth = 50f;
        public float MoveSpeed = 2f;
        public float Damage = 8f;
        public float AttackInterval = 1.2f;
        public float AttackRange = 12f;
        public float PreferredRange = 7f;
        public float ProjectileSpeed = 10f;
        public float XP = 15f;
        public int Coins = 5;
        public int Score = 50;
        public float HoverHeight = 1.5f;
        public float Radius = 0.3f;
        public float ModelScale = 0.8f;
        public bool Strafes = true;
        public int BurstCount = 1;
        public float MeleeRange = 1.4f;
        public string ColorHex = "#35D0FF";
    }

    [Serializable]
    public sealed class EquipmentDef
    {
        public string Id = "";
        public string DisplayName = "";
        public string Description = "";
        public EquipmentType Type;
        public int InitialCount = 2;
        public int MaxCount = 4;
        public float Cooldown = 8f;
        /// <summary>Fuse, cloud lifetime, shield duration or stun duration, depending on the item.</summary>
        public float Duration = 3f;
        public float Radius = 3f;
        public float Power = 50f;
        public int Price = 100;
        public int PackSize = 1;
        public int UnlockLevel = 1;
        public string IconGlyph = "G";
    }

    [Serializable]
    public sealed class CaseEntryDef
    {
        public CaseOutcomeType Outcome;
        public int Weight;
        public int MinCoins;
        public int MaxCoins;
        public int MinXp;
        public int MaxXp;
        /// <summary>Which weapon pool tier to roll for WeaponUnlock / RareWeaponUnlock outcomes.</summary>
        public int PoolTier;
    }

    [Serializable]
    public sealed class CaseDef
    {
        public string Id = "";
        public string DisplayName = "";
        public string Description = "";
        public CaseRarity Rarity;
        public int ValueCoins;
        public List<CaseEntryDef> Entries = new List<CaseEntryDef>();

        public int TotalWeight
        {
            get
            {
                int total = 0;
                for (int i = 0; i < Entries.Count; i++) total += Entries[i].Weight;
                return total;
            }
        }
    }

    [Serializable]
    public sealed class LevelMilestoneDef
    {
        public int Level;
        public int RewardCoins;
        public string RewardCaseId = "";
        public string Title = "";
    }

    public enum MissionObjectiveType
    {
        EliminateCount = 0,
        EliminateType = 1,
        SurviveWaves = 2,
        ReachScore = 3
    }

    [Serializable]
    public sealed class MissionDef
    {
        public string Id = "";
        public string DisplayName = "";
        public string Description = "";
        public MissionObjectiveType Objective;
        public int TargetCount = 5;
        public EnemyType TargetEnemyType = EnemyType.ScoutDrone;
        /// <summary>0 means no time limit.</summary>
        public float TimeLimitSeconds = 120f;
        public int Difficulty = 0;
        public int BonusCoins;
        public string ObjectiveSummary = "";
    }

    public enum AchievementMetric
    {
        Eliminations = 0,
        MatchesPlayed = 1,
        Wins = 2,
        MissionsCompleted = 3,
        CasesOpened = 4,
        BestSurvivalWave = 5,
        WeaponsOwned = 6,
        TotalCoinsEarned = 7,
        TotalScore = 8
    }

    [Serializable]
    public sealed class AchievementDef
    {
        public string Id = "";
        public string DisplayName = "";
        public string Description = "";
        public AchievementMetric Metric;
        public float Target = 1f;
        public int RewardCoins;
        public string RewardCaseId = "";
    }

    public enum DailyMetric
    {
        Eliminations = 0,
        WavesCleared = 1,
        MatchesCompleted = 2,
        Score = 3
    }

    [Serializable]
    public sealed class DailyChallengeDef
    {
        public string Id = "";
        public string Title = "";
        public string Description = "";
        public DailyMetric Metric;
        public float Goal = 20f;
    }

    /// <summary>All tunable economy values. Every reward and price in the game reads from here.</summary>
    [Serializable]
    public sealed class EconomyConfig
    {
        // Starting state
        public int StartingCoins = 200;

        // XP curve
        public int BaseXpPerLevel = 300;
        public float XpGrowth = 1.18f;
        public int MaxLevel = 50;

        // Rewards
        public int MatchCompleteCoins = 50;
        public int MatchCompleteXp = 100;
        public int MatchWinCoins = 75;
        public int MatchWinXp = 150;
        public int BotEliminationCoins = 5;
        public int BotEliminationXp = 20;
        public int WaveSurvivedCoins = 20;
        public int WaveSurvivedXp = 40;
        public int MissionCompleteCoins = 100;
        public int MissionCompleteXp = 250;
        public int DailyChallengeCoins = 150;
        public int DailyChallengeXp = 300;

        // Training gives practice only (small capped XP, no coins, no case by default)
        public int TrainingXpPerElimination = 5;
        public int TrainingMaxPaidEliminations = 12;
        public int TrainingXpOnComplete = 20;
        public bool TrainingGrantsCoins = false;
        public bool TrainingGrantsCase = false;

        // Case awards
        public bool StandardCasePerCompletedMatch = true;
        public int StandardCasePerMission = 1;

        // Anti-farm caps
        public int MaxPaidEliminationsPerMatch = 50;
        public int MaxPaidWavesPerMatch = 30;
        public int MaxCoinsPerMatch = 1200;
        public int MaxXpPerMatch = 3000;
        public int MinMatchSecondsForRewards = 20;
        public int MaxRewardEventSlots = 500;
        public int MaxTransactionsStored = 200;
        public int MaxMatchHistoryStored = 50;
        public int MaxCaseHistoryStored = 50;

        // Difficulty (index 0 = Recruit, 1 = Veteran, 2 = Elite)
        public float[] DifficultyCoinMultipliers = new float[] { 1f, 1.25f, 1.5f };
        public float[] DifficultyXpMultipliers = new float[] { 1f, 1.25f, 1.5f };
        public float[] DifficultyEnemyHealthMultipliers = new float[] { 0.85f, 1.0f, 1.2f };
        public float[] DifficultyEnemyDamageMultipliers = new float[] { 0.8f, 1.0f, 1.2f };

        // Daily challenge
        public int DailyChallengeEliminationBase = 20;
    }
}
