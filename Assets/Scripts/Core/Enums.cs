namespace Offgrid.Core
{
    /// <summary>Weapon classes shown in the Armory and Marketplace.</summary>
    public enum WeaponCategory
    {
        AssaultRifle = 0,
        Pistol = 1,
        Sniper = 2,
        Shotgun = 3,
        Heavy = 4
    }

    public enum WeaponRarity
    {
        Common = 0,
        Uncommon = 1,
        Rare = 2,
        Epic = 3,
        Legendary = 4
    }

    public enum EquipmentType
    {
        FragGrenade = 0,
        EmpGrenade = 1,
        SmokeGrenade = 2,
        EnergyShield = 3,
        ProximityMine = 4,
        HealingDevice = 5
    }

    /// <summary>
    /// Enemy archetypes. Drones are used by the solo modes and co-op survival; zombies are used by the
    /// endless Zombie Horde co-op mode. Walkers, runners and brutes are melee rushers; spitters fire from range.
    /// </summary>
    public enum EnemyType
    {
        ScoutDrone = 0,
        CombatDrone = 1,
        HeavyDrone = 2,
        EliteDrone = 3,
        ZombieWalker = 4,
        ZombieRunner = 5,
        ZombieBrute = 6,
        ZombieSpitter = 7
    }

    public enum GameMode
    {
        Training = 0,
        Survival = 1,
        Elimination = 2,
        Missions = 3,
        DroneSurvival = 4,
        TeamDeathmatch = 5,
        FreeForAll = 6,
        CoopZombieSurvival = 7,
        CoopMission = 8,
        CaptureTheZone = 9,
        /// <summary>Co-op, up to 4 players, endless levels of zombies. Each level is harder than the last.</summary>
        CoopZombieHorde = 10,
        /// <summary>Solo, one player, endless levels of zombies. Uses the same zombie types, level builder and scaling as CoopZombieHorde.</summary>
        SoloZombieHorde = 11
    }

    public enum CaseRarity
    {
        Standard = 0,
        Advanced = 1,
        Elite = 2
    }

    public enum CaseOutcomeType
    {
        Nothing = 0,
        Xp = 1,
        Coins = 2,
        WeaponUnlock = 3,
        RareWeaponUnlock = 4
    }

    public enum TransactionType
    {
        MatchComplete = 0,
        MatchWin = 1,
        BotElimination = 2,
        WaveSurvived = 3,
        MissionComplete = 4,
        DailyChallenge = 5,
        MarketplacePurchase = 6,
        EquipmentPurchase = 7,
        CaseCompensation = 8,
        CaseCoins = 9,
        LevelUpReward = 10,
        Achievement = 11,
        Adjustment = 12
    }

    /// <summary>Result codes returned by economy operations. Never used for localization keys directly.</summary>
    public static class ResultCode
    {
        public const string Ok = "ok";
        public const string Duplicate = "duplicate";
        public const string InvalidAmount = "invalid_amount";
        public const string InsufficientFunds = "insufficient_funds";
        public const string AlreadyOwned = "already_owned";
        public const string LevelLocked = "level_locked";
        public const string NotOwned = "not_owned";
        public const string NotFound = "not_found";
        public const string Invalid = "invalid";
        public const string LimitReached = "limit_reached";
        public const string NotEligible = "not_eligible";
        public const string Empty = "empty";
    }
}
