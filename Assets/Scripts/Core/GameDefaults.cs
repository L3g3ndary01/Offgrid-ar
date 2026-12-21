using System;
using System.Collections.Generic;

namespace Offgrid.Core
{
    /// <summary>Lookup wrapper around all static game definitions. Built from code defaults or from ScriptableObjects.</summary>
    public sealed class GameCatalog
    {
        public EconomyConfig Config;
        public List<WeaponDef> Weapons = new List<WeaponDef>();
        public List<EnemyDef> Enemies = new List<EnemyDef>();
        public List<EquipmentDef> Equipment = new List<EquipmentDef>();
        public List<CaseDef> Cases = new List<CaseDef>();
        public List<LevelMilestoneDef> Milestones = new List<LevelMilestoneDef>();
        public List<MissionDef> Missions = new List<MissionDef>();
        public List<AchievementDef> Achievements = new List<AchievementDef>();
        public List<DailyChallengeDef> DailyChallenges = new List<DailyChallengeDef>();

        private readonly Dictionary<string, WeaponDef> _weaponsById = new Dictionary<string, WeaponDef>();
        private readonly Dictionary<string, EnemyDef> _enemiesById = new Dictionary<string, EnemyDef>();
        private readonly Dictionary<string, EquipmentDef> _equipmentById = new Dictionary<string, EquipmentDef>();
        private readonly Dictionary<string, CaseDef> _casesById = new Dictionary<string, CaseDef>();
        private readonly Dictionary<string, MissionDef> _missionsById = new Dictionary<string, MissionDef>();
        private readonly Dictionary<string, AchievementDef> _achievementsById = new Dictionary<string, AchievementDef>();
        private readonly Dictionary<string, DailyChallengeDef> _dailyById = new Dictionary<string, DailyChallengeDef>();

        public void Index()
        {
            _weaponsById.Clear(); _enemiesById.Clear(); _equipmentById.Clear(); _casesById.Clear();
            _missionsById.Clear(); _achievementsById.Clear(); _dailyById.Clear();
            for (int i = 0; i < Weapons.Count; i++) _weaponsById[Weapons[i].Id] = Weapons[i];
            for (int i = 0; i < Enemies.Count; i++) _enemiesById[Enemies[i].Id] = Enemies[i];
            for (int i = 0; i < Equipment.Count; i++) _equipmentById[Equipment[i].Id] = Equipment[i];
            for (int i = 0; i < Cases.Count; i++) _casesById[Cases[i].Id] = Cases[i];
            for (int i = 0; i < Missions.Count; i++) _missionsById[Missions[i].Id] = Missions[i];
            for (int i = 0; i < Achievements.Count; i++) _achievementsById[Achievements[i].Id] = Achievements[i];
            for (int i = 0; i < DailyChallenges.Count; i++) _dailyById[DailyChallenges[i].Id] = DailyChallenges[i];
            if (Config == null) Config = new EconomyConfig();
        }

        public WeaponDef FindWeapon(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            WeaponDef def;
            return _weaponsById.TryGetValue(id, out def) ? def : null;
        }

        public EnemyDef FindEnemy(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            EnemyDef def;
            return _enemiesById.TryGetValue(id, out def) ? def : null;
        }

        public EquipmentDef FindEquipment(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            EquipmentDef def;
            return _equipmentById.TryGetValue(id, out def) ? def : null;
        }

        public CaseDef FindCase(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            CaseDef def;
            return _casesById.TryGetValue(id, out def) ? def : null;
        }

        public MissionDef FindMission(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            MissionDef def;
            return _missionsById.TryGetValue(id, out def) ? def : null;
        }

        public AchievementDef FindAchievement(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            AchievementDef def;
            return _achievementsById.TryGetValue(id, out def) ? def : null;
        }

        public DailyChallengeDef FindDaily(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            DailyChallengeDef def;
            return _dailyById.TryGetValue(id, out def) ? def : null;
        }

        public List<WeaponDef> WeaponsInPool(int tier)
        {
            var result = new List<WeaponDef>();
            for (int i = 0; i < Weapons.Count; i++)
            {
                if (Weapons[i].CasePoolTier == tier) result.Add(Weapons[i]);
            }
            return result;
        }

        public List<WeaponDef> WeaponsByCategory(WeaponCategory category)
        {
            var result = new List<WeaponDef>();
            for (int i = 0; i < Weapons.Count; i++)
            {
                if (Weapons[i].Category == category) result.Add(Weapons[i]);
            }
            return result;
        }

        public LevelMilestoneDef MilestoneForLevel(int level)
        {
            for (int i = 0; i < Milestones.Count; i++)
            {
                if (Milestones[i].Level == level) return Milestones[i];
            }
            return null;
        }
    }

    /// <summary>
    /// The single source of truth for starting balance, weapons, enemies, equipment, cases and progression.
    /// The Unity editor script mirrors these values into ScriptableObject assets so designers can tune them.
    /// </summary>
    public static class GameDefaults
    {
        public const string DefaultPistolId = "pistol_tactical";
        public const string StandardCaseId = "standard_case";
        public const string AdvancedCaseId = "advanced_case";
        public const string EliteCaseId = "elite_case";

        public static GameCatalog CreateCatalog()
        {
            var catalog = new GameCatalog();
            catalog.Config = new EconomyConfig();
            catalog.Weapons = CreateWeapons();
            catalog.Enemies = CreateEnemies();
            catalog.Equipment = CreateEquipment();
            catalog.Cases = CreateCases();
            catalog.Milestones = CreateMilestones();
            catalog.Missions = CreateMissions();
            catalog.Achievements = CreateAchievements();
            catalog.DailyChallenges = CreateDailyChallenges();
            catalog.Index();
            return catalog;
        }

        public static List<WeaponDef> CreateWeapons()
        {
            return new List<WeaponDef>
            {
                // ---------------- Pistols
                new WeaponDef { Id = "pistol_tactical", DisplayName = "P-9 Sidearm", Description = "Reliable tactical sidearm. Free for every operator.",
                    Category = WeaponCategory.Pistol, Rarity = WeaponRarity.Common, Price = 0, UnlockLevel = 1, OwnedByDefault = true, CasePoolTier = 0, DuplicateCompensation = 0,
                    Damage = 22f, FireRate = 4.0f, Pellets = 1, Automatic = false, Range = 40f, FalloffStart = 18f, MinDamageMultiplier = 0.6f,
                    MagazineSize = 12, ReserveAmmo = 60, ReloadTime = 1.4f, SpreadDegrees = 0.8f, RecoilKick = 1.2f, RecoilRecovery = 8f, AimSensitivityScale = 1f,
                    ModelStyle = "pistol_compact", PrimaryColorHex = "#3A4250", AccentColorHex = "#2F8CFF" },

                new WeaponDef { Id = "pistol_deagle", DisplayName = "P-50 Warden", Description = "Heavy-frame hand cannon. Slow, loud and hard hitting.",
                    Category = WeaponCategory.Pistol, Rarity = WeaponRarity.Uncommon, Price = 350, UnlockLevel = 2, OwnedByDefault = false, CasePoolTier = 1, DuplicateCompensation = 150,
                    Damage = 55f, FireRate = 1.8f, Pellets = 1, Automatic = false, Range = 50f, FalloffStart = 25f, MinDamageMultiplier = 0.65f,
                    MagazineSize = 7, ReserveAmmo = 35, ReloadTime = 1.9f, SpreadDegrees = 1.2f, RecoilKick = 3.5f, RecoilRecovery = 6f, AimSensitivityScale = 0.9f,
                    ModelStyle = "pistol_heavy", PrimaryColorHex = "#4A4E57", AccentColorHex = "#D9A441" },

                new WeaponDef { Id = "pistol_energy", DisplayName = "EP-3 Spark", Description = "Rapid energy sidearm with almost no recoil.",
                    Category = WeaponCategory.Pistol, Rarity = WeaponRarity.Uncommon, Price = 600, UnlockLevel = 6, OwnedByDefault = false, CasePoolTier = 1, DuplicateCompensation = 200,
                    Damage = 32f, FireRate = 5.0f, Pellets = 1, Automatic = false, Range = 45f, FalloffStart = 22f, MinDamageMultiplier = 0.7f,
                    MagazineSize = 16, ReserveAmmo = 80, ReloadTime = 1.3f, SpreadDegrees = 0.5f, RecoilKick = 0.8f, RecoilRecovery = 10f, AimSensitivityScale = 1f,
                    ModelStyle = "pistol_energy", PrimaryColorHex = "#1E2A3A", AccentColorHex = "#35D0FF" },

                // ---------------- Assault rifles
                new WeaponDef { Id = "ar_vanguard", DisplayName = "VK-4 Vanguard", Description = "Balanced modular assault rifle. The standard frontline choice.",
                    Category = WeaponCategory.AssaultRifle, Rarity = WeaponRarity.Common, Price = 500, UnlockLevel = 3, OwnedByDefault = false, CasePoolTier = 0, DuplicateCompensation = 200,
                    Damage = 28f, FireRate = 9.0f, Pellets = 1, Automatic = true, Range = 80f, FalloffStart = 30f, MinDamageMultiplier = 0.55f,
                    MagazineSize = 30, ReserveAmmo = 180, ReloadTime = 2.1f, SpreadDegrees = 1.6f, RecoilKick = 1.0f, RecoilRecovery = 9f, AimSensitivityScale = 0.85f,
                    ModelStyle = "ar_modular", PrimaryColorHex = "#2B3038", AccentColorHex = "#2F8CFF" },

                new WeaponDef { Id = "ar_volk", DisplayName = "VK-47 Volk", Description = "Hard-hitting assault rifle with strong recoil and a 30-round magazine.",
                    Category = WeaponCategory.AssaultRifle, Rarity = WeaponRarity.Uncommon, Price = 750, UnlockLevel = 4, OwnedByDefault = false, CasePoolTier = 0, DuplicateCompensation = 250,
                    Damage = 36f, FireRate = 7.0f, Pellets = 1, Automatic = true, Range = 80f, FalloffStart = 28f, MinDamageMultiplier = 0.55f,
                    MagazineSize = 30, ReserveAmmo = 150, ReloadTime = 2.4f, SpreadDegrees = 1.9f, RecoilKick = 1.6f, RecoilRecovery = 7f, AimSensitivityScale = 0.8f,
                    ModelStyle = "ar_classic", PrimaryColorHex = "#3D2E22", AccentColorHex = "#FF7A1A" },

                new WeaponDef { Id = "ar_scar", DisplayName = "SC-9 Ridgeback", Description = "Modern battle rifle. High accuracy with controlled bursts.",
                    Category = WeaponCategory.AssaultRifle, Rarity = WeaponRarity.Rare, Price = 1000, UnlockLevel = 8, OwnedByDefault = false, CasePoolTier = 1, DuplicateCompensation = 400,
                    Damage = 40f, FireRate = 7.5f, Pellets = 1, Automatic = true, Range = 90f, FalloffStart = 35f, MinDamageMultiplier = 0.6f,
                    MagazineSize = 25, ReserveAmmo = 150, ReloadTime = 2.2f, SpreadDegrees = 1.2f, RecoilKick = 1.3f, RecoilRecovery = 9f, AimSensitivityScale = 0.75f,
                    ModelStyle = "ar_heavy", PrimaryColorHex = "#5A5340", AccentColorHex = "#D9A441" },

                new WeaponDef { Id = "ar_plasma", DisplayName = "PL-7 Ion Lance", Description = "Plasma assault rifle. Trades fire rate for raw energy damage.",
                    Category = WeaponCategory.AssaultRifle, Rarity = WeaponRarity.Epic, Price = 1500, UnlockLevel = 12, OwnedByDefault = false, CasePoolTier = 2, DuplicateCompensation = 600,
                    Damage = 48f, FireRate = 5.5f, Pellets = 1, Automatic = true, Range = 90f, FalloffStart = 40f, MinDamageMultiplier = 0.7f,
                    MagazineSize = 20, ReserveAmmo = 120, ReloadTime = 2.0f, SpreadDegrees = 0.7f, RecoilKick = 1.0f, RecoilRecovery = 10f, AimSensitivityScale = 0.8f,
                    ModelStyle = "ar_plasma", PrimaryColorHex = "#14212E", AccentColorHex = "#35D0FF" },

                // ---------------- Shotguns
                new WeaponDef { Id = "shotgun_breacher", DisplayName = "SG-12 Breacher", Description = "Pump-action shotgun. Devastating at close range.",
                    Category = WeaponCategory.Shotgun, Rarity = WeaponRarity.Uncommon, Price = 900, UnlockLevel = 5, OwnedByDefault = false, CasePoolTier = 0, DuplicateCompensation = 300,
                    Damage = 14f, FireRate = 1.2f, Pellets = 8, Automatic = false, Range = 28f, FalloffStart = 8f, MinDamageMultiplier = 0.25f,
                    MagazineSize = 6, ReserveAmmo = 36, ReloadTime = 2.6f, SpreadDegrees = 4.5f, RecoilKick = 4.0f, RecoilRecovery = 5f, AimSensitivityScale = 0.9f,
                    ModelStyle = "shotgun_pump", PrimaryColorHex = "#2F3237", AccentColorHex = "#FF7A1A" },

                new WeaponDef { Id = "shotgun_pulse", DisplayName = "SG-P Pulse Scatter", Description = "Energy shotgun. Dense pellet spread with faster cycling.",
                    Category = WeaponCategory.Shotgun, Rarity = WeaponRarity.Rare, Price = 1400, UnlockLevel = 11, OwnedByDefault = false, CasePoolTier = 1, DuplicateCompensation = 450,
                    Damage = 11f, FireRate = 1.6f, Pellets = 10, Automatic = false, Range = 32f, FalloffStart = 10f, MinDamageMultiplier = 0.3f,
                    MagazineSize = 8, ReserveAmmo = 40, ReloadTime = 2.3f, SpreadDegrees = 4.0f, RecoilKick = 3.2f, RecoilRecovery = 6f, AimSensitivityScale = 0.9f,
                    ModelStyle = "shotgun_energy", PrimaryColorHex = "#172430", AccentColorHex = "#35D0FF" },

                // ---------------- Snipers
                new WeaponDef { Id = "sniper_apex", DisplayName = "SR-12 Apex", Description = "Bolt-action marksman rifle. One shot, one drone.",
                    Category = WeaponCategory.Sniper, Rarity = WeaponRarity.Rare, Price = 1200, UnlockLevel = 10, OwnedByDefault = false, CasePoolTier = 0, DuplicateCompensation = 400,
                    Damage = 160f, FireRate = 0.75f, Pellets = 1, Automatic = false, Range = 200f, FalloffStart = 120f, MinDamageMultiplier = 0.8f,
                    MagazineSize = 5, ReserveAmmo = 25, ReloadTime = 2.8f, SpreadDegrees = 2.2f, RecoilKick = 6.0f, RecoilRecovery = 4f, AimSensitivityScale = 0.5f,
                    ModelStyle = "sniper_bolt", PrimaryColorHex = "#2E3A2F", AccentColorHex = "#D9A441" },

                new WeaponDef { Id = "sniper_rail", DisplayName = "ES-8 Railstar", Description = "Electromagnetic rail sniper. Near-perfect accuracy, huge punch.",
                    Category = WeaponCategory.Sniper, Rarity = WeaponRarity.Epic, Price = 2200, UnlockLevel = 16, OwnedByDefault = false, CasePoolTier = 2, DuplicateCompensation = 800,
                    Damage = 220f, FireRate = 0.6f, Pellets = 1, Automatic = false, Range = 220f, FalloffStart = 150f, MinDamageMultiplier = 0.85f,
                    MagazineSize = 4, ReserveAmmo = 20, ReloadTime = 2.6f, SpreadDegrees = 0.4f, RecoilKick = 5.0f, RecoilRecovery = 5f, AimSensitivityScale = 0.4f,
                    ModelStyle = "sniper_energy", PrimaryColorHex = "#101B29", AccentColorHex = "#35D0FF" },

                // ---------------- Heavy
                new WeaponDef { Id = "heavy_cyclone", DisplayName = "MG-6 Cyclone", Description = "Rotary heavy machine gun. Massive volume of fire.",
                    Category = WeaponCategory.Heavy, Rarity = WeaponRarity.Rare, Price = 2500, UnlockLevel = 15, OwnedByDefault = false, CasePoolTier = 0, DuplicateCompensation = 800,
                    Damage = 24f, FireRate = 14.0f, Pellets = 1, Automatic = true, Range = 70f, FalloffStart = 25f, MinDamageMultiplier = 0.5f,
                    MagazineSize = 100, ReserveAmmo = 200, ReloadTime = 4.0f, SpreadDegrees = 2.8f, RecoilKick = 0.8f, RecoilRecovery = 10f, AimSensitivityScale = 0.6f,
                    ModelStyle = "heavy_rotary", PrimaryColorHex = "#262A30", AccentColorHex = "#FF7A1A" },

                new WeaponDef { Id = "heavy_nova", DisplayName = "HC-9 Nova", Description = "Heavy plasma cannon. Slow plasma shells with area impact.",
                    Category = WeaponCategory.Heavy, Rarity = WeaponRarity.Epic, Price = 3000, UnlockLevel = 18, OwnedByDefault = false, CasePoolTier = 2, DuplicateCompensation = 1000,
                    Damage = 90f, FireRate = 1.1f, Pellets = 1, Automatic = false, Range = 80f, FalloffStart = 35f, MinDamageMultiplier = 0.7f,
                    MagazineSize = 5, ReserveAmmo = 20, ReloadTime = 3.0f, SpreadDegrees = 1.5f, RecoilKick = 5.5f, RecoilRecovery = 4f, AimSensitivityScale = 0.7f,
                    ModelStyle = "heavy_plasma", PrimaryColorHex = "#1B1F2A", AccentColorHex = "#35D0FF" },

                new WeaponDef { Id = "heavy_elite", DisplayName = "XE-1 Singularity", Description = "Elite energy weapon. Continuous-fire singularity projector.",
                    Category = WeaponCategory.Heavy, Rarity = WeaponRarity.Legendary, Price = 4000, UnlockLevel = 25, OwnedByDefault = false, CasePoolTier = 3, DuplicateCompensation = 1500,
                    Damage = 70f, FireRate = 4.5f, Pellets = 1, Automatic = true, Range = 100f, FalloffStart = 45f, MinDamageMultiplier = 0.75f,
                    MagazineSize = 40, ReserveAmmo = 160, ReloadTime = 2.8f, SpreadDegrees = 0.9f, RecoilKick = 1.8f, RecoilRecovery = 8f, AimSensitivityScale = 0.65f,
                    ModelStyle = "heavy_elite", PrimaryColorHex = "#0E1420", AccentColorHex = "#D9A441" }
            };
        }

        public static List<EnemyDef> CreateEnemies()
        {
            return new List<EnemyDef>
            {
                new EnemyDef { Id = "scout_drone", DisplayName = "Scout Drone", Type = EnemyType.ScoutDrone,
                    MaxHealth = 45f, MoveSpeed = 2.6f, Damage = 6f, AttackInterval = 1.2f, AttackRange = 12f, PreferredRange = 6f, ProjectileSpeed = 9f,
                    XP = 15f, Coins = 5, Score = 50, HoverHeight = 1.4f, Radius = 0.28f, ModelScale = 0.7f, Strafes = true, BurstCount = 1, MeleeRange = 1.4f, ColorHex = "#35D0FF" },

                new EnemyDef { Id = "combat_drone", DisplayName = "Combat Drone", Type = EnemyType.CombatDrone,
                    MaxHealth = 110f, MoveSpeed = 2.0f, Damage = 11f, AttackInterval = 1.0f, AttackRange = 14f, PreferredRange = 8f, ProjectileSpeed = 12f,
                    XP = 25f, Coins = 5, Score = 100, HoverHeight = 1.8f, Radius = 0.36f, ModelScale = 0.9f, Strafes = true, BurstCount = 2, MeleeRange = 1.5f, ColorHex = "#FF7A1A" },

                new EnemyDef { Id = "heavy_drone", DisplayName = "Heavy Drone", Type = EnemyType.HeavyDrone,
                    MaxHealth = 320f, MoveSpeed = 1.1f, Damage = 22f, AttackInterval = 1.8f, AttackRange = 12f, PreferredRange = 7f, ProjectileSpeed = 8f,
                    XP = 60f, Coins = 5, Score = 250, HoverHeight = 2.1f, Radius = 0.55f, ModelScale = 1.3f, Strafes = false, BurstCount = 1, MeleeRange = 1.8f, ColorHex = "#FF3B4E" },

                new EnemyDef { Id = "elite_drone", DisplayName = "Elite Drone", Type = EnemyType.EliteDrone,
                    MaxHealth = 600f, MoveSpeed = 1.7f, Damage = 18f, AttackInterval = 0.7f, AttackRange = 18f, PreferredRange = 10f, ProjectileSpeed = 16f,
                    XP = 120f, Coins = 5, Score = 500, HoverHeight = 2.3f, Radius = 0.6f, ModelScale = 1.4f, Strafes = true, BurstCount = 3, MeleeRange = 2.0f, ColorHex = "#D9A441" },

                // ---- Zombie Horde enemies (endless co-op mode). The model root is at torso height, so HoverHeight is the body centre.
                new EnemyDef { Id = "zombie_walker", DisplayName = "Zombie Walker", Type = EnemyType.ZombieWalker,
                    MaxHealth = 75f, MoveSpeed = 1.35f, Damage = 11f, AttackInterval = 1.15f, AttackRange = 1.6f, PreferredRange = 1.4f, ProjectileSpeed = 0f,
                    XP = 18f, Coins = 5, Score = 60, HoverHeight = 0.96f, Radius = 0.34f, ModelScale = 1.0f, Strafes = false, BurstCount = 1, MeleeRange = 1.45f, ColorHex = "#7BE05A" },

                new EnemyDef { Id = "zombie_runner", DisplayName = "Zombie Runner", Type = EnemyType.ZombieRunner,
                    MaxHealth = 42f, MoveSpeed = 2.85f, Damage = 8f, AttackInterval = 0.85f, AttackRange = 1.5f, PreferredRange = 1.3f, ProjectileSpeed = 0f,
                    XP = 22f, Coins = 5, Score = 80, HoverHeight = 0.86f, Radius = 0.3f, ModelScale = 0.9f, Strafes = false, BurstCount = 1, MeleeRange = 1.35f, ColorHex = "#FF6A3D" },

                new EnemyDef { Id = "zombie_brute", DisplayName = "Zombie Brute", Type = EnemyType.ZombieBrute,
                    MaxHealth = 420f, MoveSpeed = 0.95f, Damage = 30f, AttackInterval = 1.8f, AttackRange = 2.1f, PreferredRange = 1.8f, ProjectileSpeed = 0f,
                    XP = 75f, Coins = 5, Score = 300, HoverHeight = 1.28f, Radius = 0.55f, ModelScale = 1.35f, Strafes = false, BurstCount = 1, MeleeRange = 1.9f, ColorHex = "#A855F7" },

                new EnemyDef { Id = "zombie_spitter", DisplayName = "Zombie Spitter", Type = EnemyType.ZombieSpitter,
                    MaxHealth = 85f, MoveSpeed = 1.15f, Damage = 13f, AttackInterval = 2.1f, AttackRange = 11f, PreferredRange = 6.5f, ProjectileSpeed = 9f,
                    XP = 35f, Coins = 5, Score = 150, HoverHeight = 1.05f, Radius = 0.36f, ModelScale = 1.05f, Strafes = false, BurstCount = 1, MeleeRange = 1.5f, ColorHex = "#D4FF3A" }
            };
        }

        public static List<EquipmentDef> CreateEquipment()
        {
            return new List<EquipmentDef>
            {
                new EquipmentDef { Id = "frag_grenade", DisplayName = "Virtual Frag Grenade", Description = "Bursts after a short fuse. Damages every drone inside its blast ring.",
                    Type = EquipmentType.FragGrenade, InitialCount = 3, MaxCount = 6, Cooldown = 6f, Duration = 2.2f, Radius = 4f, Power = 90f, Price = 60, PackSize = 1, UnlockLevel = 1, IconGlyph = "FR" },
                new EquipmentDef { Id = "emp_grenade", DisplayName = "EMP Grenade", Description = "Disables drones in range for several seconds and deals light damage.",
                    Type = EquipmentType.EmpGrenade, InitialCount = 2, MaxCount = 5, Cooldown = 12f, Duration = 4f, Radius = 5f, Power = 30f, Price = 100, PackSize = 1, UnlockLevel = 2, IconGlyph = "EM" },
                new EquipmentDef { Id = "smoke_grenade", DisplayName = "Smoke Grenade", Description = "Creates a sensor cloud. Drones cannot see through it.",
                    Type = EquipmentType.SmokeGrenade, InitialCount = 2, MaxCount = 5, Cooldown = 10f, Duration = 9f, Radius = 3.2f, Power = 0f, Price = 80, PackSize = 1, UnlockLevel = 1, IconGlyph = "SM" },
                new EquipmentDef { Id = "energy_shield", DisplayName = "Energy Shield", Description = "Deployable barrier that absorbs incoming fire for a short time.",
                    Type = EquipmentType.EnergyShield, InitialCount = 1, MaxCount = 4, Cooldown = 20f, Duration = 8f, Radius = 2.2f, Power = 150f, Price = 150, PackSize = 1, UnlockLevel = 3, IconGlyph = "SH" },
                new EquipmentDef { Id = "prox_mine", DisplayName = "Proximity Mine", Description = "Arms after a moment and detonates when a drone moves close.",
                    Type = EquipmentType.ProximityMine, InitialCount = 2, MaxCount = 5, Cooldown = 8f, Duration = 30f, Radius = 3f, Power = 120f, Price = 120, PackSize = 1, UnlockLevel = 2, IconGlyph = "MN" },
                new EquipmentDef { Id = "heal_device", DisplayName = "Healing Device", Description = "Restores health over three seconds. Cannot exceed maximum health.",
                    Type = EquipmentType.HealingDevice, InitialCount = 2, MaxCount = 5, Cooldown = 15f, Duration = 3f, Radius = 0f, Power = 45f, Price = 100, PackSize = 1, UnlockLevel = 1, IconGlyph = "HL" }
            };
        }

        public static List<CaseDef> CreateCases()
        {
            return new List<CaseDef>
            {
                new CaseDef { Id = StandardCaseId, DisplayName = "Standard Case", Description = "Standard supply drop. Contains XP, coins or a weapon part.",
                    Rarity = CaseRarity.Standard, ValueCoins = 300, Entries = new List<CaseEntryDef>
                    {
                        new CaseEntryDef { Outcome = CaseOutcomeType.Nothing, Weight = 10 },
                        new CaseEntryDef { Outcome = CaseOutcomeType.Xp, Weight = 35, MinXp = 50, MaxXp = 150 },
                        new CaseEntryDef { Outcome = CaseOutcomeType.Coins, Weight = 35, MinCoins = 40, MaxCoins = 120 },
                        new CaseEntryDef { Outcome = CaseOutcomeType.WeaponUnlock, Weight = 15, PoolTier = 1 },
                        new CaseEntryDef { Outcome = CaseOutcomeType.RareWeaponUnlock, Weight = 5, PoolTier = 2 }
                    } },

                new CaseDef { Id = AdvancedCaseId, DisplayName = "Advanced Case", Description = "Advanced supply drop. Better odds for weapons and rare unlocks.",
                    Rarity = CaseRarity.Advanced, ValueCoins = 800, Entries = new List<CaseEntryDef>
                    {
                        new CaseEntryDef { Outcome = CaseOutcomeType.Nothing, Weight = 5 },
                        new CaseEntryDef { Outcome = CaseOutcomeType.Xp, Weight = 25, MinXp = 150, MaxXp = 350 },
                        new CaseEntryDef { Outcome = CaseOutcomeType.Coins, Weight = 30, MinCoins = 150, MaxCoins = 350 },
                        new CaseEntryDef { Outcome = CaseOutcomeType.WeaponUnlock, Weight = 25, PoolTier = 2 },
                        new CaseEntryDef { Outcome = CaseOutcomeType.RareWeaponUnlock, Weight = 15, PoolTier = 3 }
                    } },

                new CaseDef { Id = EliteCaseId, DisplayName = "Elite Case", Description = "Elite supply drop. Guaranteed reward, high chance of elite weapon unlock.",
                    Rarity = CaseRarity.Elite, ValueCoins = 2000, Entries = new List<CaseEntryDef>
                    {
                        new CaseEntryDef { Outcome = CaseOutcomeType.Xp, Weight = 15, MinXp = 400, MaxXp = 800 },
                        new CaseEntryDef { Outcome = CaseOutcomeType.Coins, Weight = 20, MinCoins = 400, MaxCoins = 800 },
                        new CaseEntryDef { Outcome = CaseOutcomeType.WeaponUnlock, Weight = 30, PoolTier = 2 },
                        new CaseEntryDef { Outcome = CaseOutcomeType.RareWeaponUnlock, Weight = 35, PoolTier = 3 }
                    } }
            };
        }

        public static List<LevelMilestoneDef> CreateMilestones()
        {
            return new List<LevelMilestoneDef>
            {
                new LevelMilestoneDef { Level = 2, RewardCoins = 50, Title = "Field training complete" },
                new LevelMilestoneDef { Level = 3, RewardCoins = 100, Title = "Assault rifle access: VK-4 Vanguard" },
                new LevelMilestoneDef { Level = 5, RewardCoins = 150, Title = "Shotgun access: SG-12 Breacher" },
                new LevelMilestoneDef { Level = 7, RewardCoins = 0, RewardCaseId = AdvancedCaseId, Title = "Advanced Case unlocked" },
                new LevelMilestoneDef { Level = 10, RewardCoins = 250, Title = "Sniper access: SR-12 Apex" },
                new LevelMilestoneDef { Level = 15, RewardCoins = 300, Title = "Heavy weapon access: MG-6 Cyclone" },
                new LevelMilestoneDef { Level = 20, RewardCoins = 0, RewardCaseId = EliteCaseId, Title = "Elite Case unlocked" },
                new LevelMilestoneDef { Level = 25, RewardCoins = 500, Title = "Elite weapon access: XE-1 Singularity" },
                new LevelMilestoneDef { Level = 30, RewardCoins = 0, RewardCaseId = AdvancedCaseId, Title = "Veteran supply drop" },
                new LevelMilestoneDef { Level = 40, RewardCoins = 0, RewardCaseId = EliteCaseId, Title = "Master supply drop" }
            };
        }

        public static List<MissionDef> CreateMissions()
        {
            return new List<MissionDef>
            {
                new MissionDef { Id = "mission_first_contact", DisplayName = "First Contact", Description = "Scout drones are probing the grid. Push them back.",
                    Objective = MissionObjectiveType.EliminateCount, TargetCount = 8, TimeLimitSeconds = 150f, Difficulty = 0, BonusCoins = 0, ObjectiveSummary = "Eliminate 8 drones" },
                new MissionDef { Id = "mission_heavy_metal", DisplayName = "Heavy Metal", Description = "Two Heavy Drones are guarding the relay. Break them.",
                    Objective = MissionObjectiveType.EliminateType, TargetEnemyType = EnemyType.HeavyDrone, TargetCount = 2, TimeLimitSeconds = 180f, Difficulty = 0, BonusCoins = 25, ObjectiveSummary = "Destroy 2 Heavy Drones" },
                new MissionDef { Id = "mission_signal_blackout", DisplayName = "Signal Blackout", Description = "Hold the field while the jammer charges. Survive four waves.",
                    Objective = MissionObjectiveType.SurviveWaves, TargetCount = 4, TimeLimitSeconds = 0f, Difficulty = 1, BonusCoins = 25, ObjectiveSummary = "Survive 4 waves" },
                new MissionDef { Id = "mission_elite_hunt", DisplayName = "Elite Hunt", Description = "An Elite Drone is on the field. Track it and shut it down.",
                    Objective = MissionObjectiveType.EliminateType, TargetEnemyType = EnemyType.EliteDrone, TargetCount = 1, TimeLimitSeconds = 180f, Difficulty = 1, BonusCoins = 50, ObjectiveSummary = "Destroy 1 Elite Drone" },
                new MissionDef { Id = "mission_grid_assault", DisplayName = "Grid Assault", Description = "Score 2,500 points before the timer runs out.",
                    Objective = MissionObjectiveType.ReachScore, TargetCount = 2500, TimeLimitSeconds = 180f, Difficulty = 1, BonusCoins = 50, ObjectiveSummary = "Reach 2,500 score" }
            };
        }

        public static List<AchievementDef> CreateAchievements()
        {
            return new List<AchievementDef>
            {
                new AchievementDef { Id = "ach_first_blood", DisplayName = "First Blood", Description = "Eliminate your first drone.", Metric = AchievementMetric.Eliminations, Target = 1, RewardCoins = 25 },
                new AchievementDef { Id = "ach_drone_hunter", DisplayName = "Drone Hunter", Description = "Eliminate 50 drones.", Metric = AchievementMetric.Eliminations, Target = 50, RewardCoins = 150 },
                new AchievementDef { Id = "ach_exterminator", DisplayName = "Exterminator", Description = "Eliminate 250 drones.", Metric = AchievementMetric.Eliminations, Target = 250, RewardCoins = 400, RewardCaseId = AdvancedCaseId },
                new AchievementDef { Id = "ach_survivor", DisplayName = "Survivor", Description = "Reach wave 10 in Survival or Drone Survival.", Metric = AchievementMetric.BestSurvivalWave, Target = 10, RewardCoins = 200 },
                new AchievementDef { Id = "ach_untouchable", DisplayName = "Untouchable", Description = "Reach wave 20 in Survival or Drone Survival.", Metric = AchievementMetric.BestSurvivalWave, Target = 20, RewardCoins = 500, RewardCaseId = AdvancedCaseId },
                new AchievementDef { Id = "ach_veteran", DisplayName = "Veteran", Description = "Complete 10 matches.", Metric = AchievementMetric.MatchesPlayed, Target = 10, RewardCoins = 150 },
                new AchievementDef { Id = "ach_centurion", DisplayName = "Centurion", Description = "Complete 50 matches.", Metric = AchievementMetric.MatchesPlayed, Target = 50, RewardCoins = 400, RewardCaseId = AdvancedCaseId },
                new AchievementDef { Id = "ach_champion", DisplayName = "Champion", Description = "Win 5 matches.", Metric = AchievementMetric.Wins, Target = 5, RewardCoins = 200 },
                new AchievementDef { Id = "ach_legend", DisplayName = "Legend", Description = "Win 25 matches.", Metric = AchievementMetric.Wins, Target = 25, RewardCoins = 500, RewardCaseId = AdvancedCaseId },
                new AchievementDef { Id = "ach_collector", DisplayName = "Collector", Description = "Own 5 weapons.", Metric = AchievementMetric.WeaponsOwned, Target = 5, RewardCoins = 300 },
                new AchievementDef { Id = "ach_arsenal", DisplayName = "Arsenal", Description = "Own 10 weapons.", Metric = AchievementMetric.WeaponsOwned, Target = 10, RewardCoins = 800, RewardCaseId = AdvancedCaseId },
                new AchievementDef { Id = "ach_lucky_open", DisplayName = "Case Cracker", Description = "Open 10 cases.", Metric = AchievementMetric.CasesOpened, Target = 10, RewardCoins = 200 },
                new AchievementDef { Id = "ach_mission_runner", DisplayName = "Mission Runner", Description = "Complete 5 missions.", Metric = AchievementMetric.MissionsCompleted, Target = 5, RewardCoins = 250, RewardCaseId = StandardCaseId },
                new AchievementDef { Id = "ach_high_roller", DisplayName = "High Roller", Description = "Earn 5,000 OFFGRID COINS in total.", Metric = AchievementMetric.TotalCoinsEarned, Target = 5000, RewardCoins = 300 },
                new AchievementDef { Id = "ach_point_master", DisplayName = "Point Master", Description = "Score 25,000 points in total.", Metric = AchievementMetric.TotalScore, Target = 25000, RewardCoins = 300 }
            };
        }

        public static List<DailyChallengeDef> CreateDailyChallenges()
        {
            return new List<DailyChallengeDef>
            {
                new DailyChallengeDef { Id = "daily_elim_20", Title = "Drone Sweep", Description = "Eliminate 20 drones.", Metric = DailyMetric.Eliminations, Goal = 20f },
                new DailyChallengeDef { Id = "daily_elim_35", Title = "Drone Purge", Description = "Eliminate 35 drones.", Metric = DailyMetric.Eliminations, Goal = 35f },
                new DailyChallengeDef { Id = "daily_waves_5", Title = "Hold the Line", Description = "Clear 5 enemy waves.", Metric = DailyMetric.WavesCleared, Goal = 5f },
                new DailyChallengeDef { Id = "daily_matches_3", Title = "Field Duty", Description = "Complete 3 matches.", Metric = DailyMetric.MatchesCompleted, Goal = 3f },
                new DailyChallengeDef { Id = "daily_score_2000", Title = "Point Runner", Description = "Score 2,000 points.", Metric = DailyMetric.Score, Goal = 2000f }
            };
        }
    }
}
