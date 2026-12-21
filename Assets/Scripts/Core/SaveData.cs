using System;
using System.Collections.Generic;

namespace Offgrid.Core
{
    /// <summary>Root of the local save file. All fields are plain data so it can be serialized by Json.</summary>
    public sealed class SaveData
    {
        public int Version = SaveCodec.CurrentVersion;
        public ProfileData Profile = new ProfileData();
        public WalletData Wallet = new WalletData();
        public InventoryData Inventory = new InventoryData();
        public LoadoutData Loadout = new LoadoutData();
        public CaseData Cases = new CaseData();
        public StatsData Stats = new StatsData();
        public List<AchievementState> Achievements = new List<AchievementState>();
        public List<TransactionRecord> Transactions = new List<TransactionRecord>();
        public List<MatchRecord> MatchHistory = new List<MatchRecord>();
        public ChallengeData DailyChallenge = new ChallengeData();
        public SettingsData Settings = new SettingsData();
        public List<string> ClaimedLevelRewards = new List<string>();
        /// <summary>Idempotency keys for rewards already claimed (match rewards, daily claims, milestones).</summary>
        public List<string> ProcessedEvents = new List<string>();
        public long CreatedAtUnix;
        public long LastSavedAtUnix;
    }

    public sealed class ProfileData
    {
        public string PlayerId = "";
        public string Username = "Operator";
        public long TotalXp;
    }

    public sealed class WalletData
    {
        public long Coins;
        public long TotalCoinsEarned;
        public long TotalCoinsSpent;
    }

    public sealed class EquipmentStack
    {
        public string EquipmentId = "";
        public int Count;
    }

    public sealed class InventoryData
    {
        public List<string> OwnedWeapons = new List<string>();
        public List<EquipmentStack> Equipment = new List<EquipmentStack>();
    }

    public sealed class LoadoutData
    {
        public string PrimaryWeaponId = "";
        public string SecondaryWeaponId = GameDefaults.DefaultPistolId;
        /// <summary>Four equipment slots shown on the combat HUD.</summary>
        public List<string> EquipmentSlots = new List<string>();
    }

    public sealed class OwnedCaseStack
    {
        public string CaseId = "";
        public int Count;
    }

    public sealed class CaseHistoryEntry
    {
        public string OpenId = "";
        public long UnixTime;
        public string CaseId = "";
        public CaseOutcomeType Outcome;
        public string RewardDescription = "";
        public int Coins;
        public int Xp;
        public string WeaponId = "";
        public bool WasDuplicate;
        public int CompensationCoins;
    }

    public sealed class CaseData
    {
        public List<OwnedCaseStack> Owned = new List<OwnedCaseStack>();
        public List<CaseHistoryEntry> History = new List<CaseHistoryEntry>();
    }

    public sealed class StatsData
    {
        public int MatchesPlayed;
        public int Wins;
        public int Losses;
        public int Eliminations;
        public int Deaths;
        public int BestSurvivalWave;
        public long TotalScore;
        public int MissionsCompleted;
        public int CasesOpened;
        public int MultiplayerMatches;
        public float PlayTimeSeconds;
        public int TotalWavesCleared;
    }

    public sealed class AchievementState
    {
        public string Id = "";
        public float Progress;
        public bool Unlocked;
        public long UnlockedAtUnix;
    }

    public sealed class TransactionRecord
    {
        public string Id = "";
        public long UnixTime;
        public TransactionType Type;
        /// <summary>Signed amount: positive = income, negative = spending.</summary>
        public long Amount;
        public long BalanceAfter;
        public string Note = "";
        public string EventId = "";
    }

    public sealed class MatchRecord
    {
        public string MatchId = "";
        public GameMode Mode;
        public int Difficulty;
        public bool Completed;
        public bool Won;
        public bool RewardsEligible;
        public int Score;
        public int Eliminations;
        public int Deaths;
        public int WavesCleared;
        public float DurationSeconds;
        public int CoinsEarned;
        public int XpEarned;
        public string MissionId = "";
        public string CaseAwarded = "";
        public long UnixTime;
    }

    public sealed class ChallengeData
    {
        public string DateKey = "";
        public string ChallengeId = "";
        public float Progress;
        public float Goal;
        public bool Claimed;
        public int RewardCoins;
        public int RewardXp;
    }

    public sealed class SettingsData
    {
        public float AimSensitivity = 1f;
        public float MasterVolume = 0.85f;
        public float SfxVolume = 0.9f;
        public bool HapticsEnabled = true;
        public bool ShowFps = false;
        /// <summary>0 = Solo 3x3 m, 1 = Small multiplayer 5x5 m, 2 = Large multiplayer 8x8 m, 3 = Custom.</summary>
        public int BoundaryPreset = 0;
        public float CustomBoundaryWidth = 5f;
        public float CustomBoundaryDepth = 5f;
        /// <summary>0 = Performance, 1 = Balanced, 2 = Quality.</summary>
        public int GraphicsQuality = 1;
        public bool TutorialAccepted = false;
        public int PreferredDifficulty = 0;
    }
}
