using System.Collections.Generic;
using Offgrid.Core;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>ScriptableObject form of a weapon. The editor script fills these from GameDefaults; designers can tune them.</summary>
    [CreateAssetMenu(fileName = "WeaponDefinition", menuName = "OFFGRID AR/Weapon Definition")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        public string id = "";
        public string displayName = "";
        public string description = "";
        public WeaponCategory category;
        public WeaponRarity rarity;
        public int price;
        public int unlockLevel = 1;
        public bool ownedByDefault;
        public int casePoolTier;
        public int duplicateCompensation;
        public float damage = 10f;
        public float fireRate = 1f;
        public int pellets = 1;
        public bool automatic;
        public float range = 50f;
        public float falloffStart = 20f;
        public float minDamageMultiplier = 0.5f;
        public int magazineSize = 10;
        public int reserveAmmo = 50;
        public float reloadTime = 1.5f;
        public float spreadDegrees = 1f;
        public float recoilKick = 1f;
        public float recoilRecovery = 8f;
        public float aimSensitivityScale = 1f;
        public string modelStyle = "rifle";
        public string primaryColorHex = "#3A4250";
        public string accentColorHex = "#2F8CFF";

        public WeaponDef ToDef()
        {
            return new WeaponDef
            {
                Id = id, DisplayName = displayName, Description = description, Category = category, Rarity = rarity,
                Price = price, UnlockLevel = unlockLevel, OwnedByDefault = ownedByDefault, CasePoolTier = casePoolTier,
                DuplicateCompensation = duplicateCompensation, Damage = damage, FireRate = fireRate, Pellets = pellets,
                Automatic = automatic, Range = range, FalloffStart = falloffStart, MinDamageMultiplier = minDamageMultiplier,
                MagazineSize = magazineSize, ReserveAmmo = reserveAmmo, ReloadTime = reloadTime, SpreadDegrees = spreadDegrees,
                RecoilKick = recoilKick, RecoilRecovery = recoilRecovery, AimSensitivityScale = aimSensitivityScale,
                ModelStyle = modelStyle, PrimaryColorHex = primaryColorHex, AccentColorHex = accentColorHex
            };
        }

        public void CopyFrom(WeaponDef def)
        {
            id = def.Id; displayName = def.DisplayName; description = def.Description; category = def.Category; rarity = def.Rarity;
            price = def.Price; unlockLevel = def.UnlockLevel; ownedByDefault = def.OwnedByDefault; casePoolTier = def.CasePoolTier;
            duplicateCompensation = def.DuplicateCompensation; damage = def.Damage; fireRate = def.FireRate; pellets = def.Pellets;
            automatic = def.Automatic; range = def.Range; falloffStart = def.FalloffStart; minDamageMultiplier = def.MinDamageMultiplier;
            magazineSize = def.MagazineSize; reserveAmmo = def.ReserveAmmo; reloadTime = def.ReloadTime; spreadDegrees = def.SpreadDegrees;
            recoilKick = def.RecoilKick; recoilRecovery = def.RecoilRecovery; aimSensitivityScale = def.AimSensitivityScale;
            modelStyle = def.ModelStyle; primaryColorHex = def.PrimaryColorHex; accentColorHex = def.AccentColorHex;
        }
    }

    [CreateAssetMenu(fileName = "EnemyDefinition", menuName = "OFFGRID AR/Enemy Definition")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        public string id = "";
        public string displayName = "";
        public EnemyType type;
        public float maxHealth = 50f;
        public float moveSpeed = 2f;
        public float damage = 8f;
        public float attackInterval = 1.2f;
        public float attackRange = 12f;
        public float preferredRange = 7f;
        public float projectileSpeed = 10f;
        public float xp = 15f;
        public int coins = 5;
        public int score = 50;
        public float hoverHeight = 1.5f;
        public float radius = 0.3f;
        public float modelScale = 0.8f;
        public bool strafes = true;
        public int burstCount = 1;
        public float meleeRange = 1.4f;
        public string colorHex = "#35D0FF";

        public EnemyDef ToDef()
        {
            return new EnemyDef
            {
                Id = id, DisplayName = displayName, Type = type, MaxHealth = maxHealth, MoveSpeed = moveSpeed, Damage = damage,
                AttackInterval = attackInterval, AttackRange = attackRange, PreferredRange = preferredRange, ProjectileSpeed = projectileSpeed,
                XP = xp, Coins = coins, Score = score, HoverHeight = hoverHeight, Radius = radius, ModelScale = modelScale,
                Strafes = strafes, BurstCount = burstCount, MeleeRange = meleeRange, ColorHex = colorHex
            };
        }

        public void CopyFrom(EnemyDef def)
        {
            id = def.Id; displayName = def.DisplayName; type = def.Type; maxHealth = def.MaxHealth; moveSpeed = def.MoveSpeed;
            damage = def.Damage; attackInterval = def.AttackInterval; attackRange = def.AttackRange; preferredRange = def.PreferredRange;
            projectileSpeed = def.ProjectileSpeed; xp = def.XP; coins = def.Coins; score = def.Score; hoverHeight = def.HoverHeight;
            radius = def.Radius; modelScale = def.ModelScale; strafes = def.Strafes; burstCount = def.BurstCount; meleeRange = def.MeleeRange;
            colorHex = def.ColorHex;
        }
    }

    [CreateAssetMenu(fileName = "EquipmentDefinition", menuName = "OFFGRID AR/Equipment Definition")]
    public sealed class EquipmentDefinition : ScriptableObject
    {
        public string id = "";
        public string displayName = "";
        public string description = "";
        public EquipmentType type;
        public int initialCount = 2;
        public int maxCount = 4;
        public float cooldown = 8f;
        public float duration = 3f;
        public float radius = 3f;
        public float power = 50f;
        public int price = 100;
        public int packSize = 1;
        public int unlockLevel = 1;
        public string iconGlyph = "G";

        public EquipmentDef ToDef()
        {
            return new EquipmentDef
            {
                Id = id, DisplayName = displayName, Description = description, Type = type, InitialCount = initialCount, MaxCount = maxCount,
                Cooldown = cooldown, Duration = duration, Radius = radius, Power = power, Price = price, PackSize = packSize,
                UnlockLevel = unlockLevel, IconGlyph = iconGlyph
            };
        }

        public void CopyFrom(EquipmentDef def)
        {
            id = def.Id; displayName = def.DisplayName; description = def.Description; type = def.Type; initialCount = def.InitialCount;
            maxCount = def.MaxCount; cooldown = def.Cooldown; duration = def.Duration; radius = def.Radius; power = def.Power; price = def.Price;
            packSize = def.PackSize; unlockLevel = def.UnlockLevel; iconGlyph = def.IconGlyph;
        }
    }

    [CreateAssetMenu(fileName = "CaseDefinition", menuName = "OFFGRID AR/Case Definition")]
    public sealed class CaseDefinition : ScriptableObject
    {
        [System.Serializable]
        public sealed class Entry
        {
            public CaseOutcomeType outcome;
            public int weight;
            public int minCoins;
            public int maxCoins;
            public int minXp;
            public int maxXp;
            public int poolTier;
        }

        public string id = "";
        public string displayName = "";
        public string description = "";
        public CaseRarity rarity;
        public int valueCoins;
        public List<Entry> entries = new List<Entry>();

        public CaseDef ToDef()
        {
            var def = new CaseDef { Id = id, DisplayName = displayName, Description = description, Rarity = rarity, ValueCoins = valueCoins };
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                def.Entries.Add(new CaseEntryDef { Outcome = e.outcome, Weight = e.weight, MinCoins = e.minCoins, MaxCoins = e.maxCoins, MinXp = e.minXp, MaxXp = e.maxXp, PoolTier = e.poolTier });
            }
            return def;
        }

        public void CopyFrom(CaseDef def)
        {
            id = def.Id; displayName = def.DisplayName; description = def.Description; rarity = def.Rarity; valueCoins = def.ValueCoins;
            entries = new List<Entry>();
            for (int i = 0; i < def.Entries.Count; i++)
            {
                var e = def.Entries[i];
                entries.Add(new Entry { outcome = e.Outcome, weight = e.Weight, minCoins = e.MinCoins, maxCoins = e.MaxCoins, minXp = e.MinXp, maxXp = e.MaxXp, poolTier = e.PoolTier });
            }
        }
    }

    /// <summary>Single configurable database asset. Loaded from Resources/OffgridGameDatabase; code defaults are the fallback.</summary>
    [CreateAssetMenu(fileName = "OffgridGameDatabase", menuName = "OFFGRID AR/Game Database")]
    public sealed class GameDatabase : ScriptableObject
    {
        public const string ResourcePath = "OffgridGameDatabase";

        public int schemaVersion = 1;
        public EconomyConfig economy = new EconomyConfig();
        public List<WeaponDefinition> weapons = new List<WeaponDefinition>();
        public List<EnemyDefinition> enemies = new List<EnemyDefinition>();
        public List<EquipmentDefinition> equipment = new List<EquipmentDefinition>();
        public List<CaseDefinition> cases = new List<CaseDefinition>();

        public GameCatalog BuildCatalog()
        {
            var catalog = new GameCatalog();
            catalog.Config = economy ?? new EconomyConfig();
            catalog.Weapons = new List<WeaponDef>();
            catalog.Enemies = new List<EnemyDef>();
            catalog.Equipment = new List<EquipmentDef>();
            catalog.Cases = new List<CaseDef>();
            for (int i = 0; i < weapons.Count; i++) if (weapons[i] != null) catalog.Weapons.Add(weapons[i].ToDef());
            for (int i = 0; i < enemies.Count; i++) if (enemies[i] != null) catalog.Enemies.Add(enemies[i].ToDef());
            for (int i = 0; i < equipment.Count; i++) if (equipment[i] != null) catalog.Equipment.Add(equipment[i].ToDef());
            for (int i = 0; i < cases.Count; i++) if (cases[i] != null) catalog.Cases.Add(cases[i].ToDef());
            catalog.Milestones = GameDefaults.CreateMilestones();
            catalog.Missions = GameDefaults.CreateMissions();
            catalog.Achievements = GameDefaults.CreateAchievements();
            catalog.DailyChallenges = GameDefaults.CreateDailyChallenges();
            catalog.Index();
            return catalog;
        }

        public static GameDatabase LoadOrCreateDefault()
        {
            GameDatabase db = Resources.Load<GameDatabase>(ResourcePath);
            if (db != null && db.weapons != null && db.weapons.Count > 0 && db.enemies != null && db.enemies.Count > 0 &&
                db.equipment != null && db.equipment.Count > 0 && db.cases != null && db.cases.Count > 0)
            {
                EnsureDefaultEnemies(db);
                return db;
            }
            return CreateRuntimeDefault();
        }

        /// <summary>
        /// Adds default enemies that are missing from an older database asset (for example the Zombie Horde enemies),
        /// so an existing project keeps working after an update without rebuilding the asset by hand.
        /// </summary>
        public static void EnsureDefaultEnemies(GameDatabase db)
        {
            if (db == null) return;
            if (db.enemies == null) db.enemies = new List<EnemyDefinition>();
            List<EnemyDef> defaults = GameDefaults.CreateEnemies();
            for (int d = 0; d < defaults.Count; d++)
            {
                EnemyDef def = defaults[d];
                bool found = false;
                for (int i = 0; i < db.enemies.Count; i++)
                {
                    if (db.enemies[i] != null && db.enemies[i].id == def.Id) { found = true; break; }
                }
                if (found) continue;
                var so = CreateInstance<EnemyDefinition>();
                so.CopyFrom(def);
                so.name = "Enemy_" + def.Id;
                db.enemies.Add(so);
            }
        }

        /// <summary>Builds an in-memory database from code defaults when no asset exists (for example in a raw checkout).</summary>
        public static GameDatabase CreateRuntimeDefault()
        {
            var db = CreateInstance<GameDatabase>();
            db.economy = new EconomyConfig();
            db.weapons = new List<WeaponDefinition>();
            foreach (var def in GameDefaults.CreateWeapons())
            {
                var so = CreateInstance<WeaponDefinition>();
                so.CopyFrom(def);
                db.weapons.Add(so);
            }
            db.enemies = new List<EnemyDefinition>();
            foreach (var def in GameDefaults.CreateEnemies())
            {
                var so = CreateInstance<EnemyDefinition>();
                so.CopyFrom(def);
                db.enemies.Add(so);
            }
            db.equipment = new List<EquipmentDefinition>();
            foreach (var def in GameDefaults.CreateEquipment())
            {
                var so = CreateInstance<EquipmentDefinition>();
                so.CopyFrom(def);
                db.equipment.Add(so);
            }
            db.cases = new List<CaseDefinition>();
            foreach (var def in GameDefaults.CreateCases())
            {
                var so = CreateInstance<CaseDefinition>();
                so.CopyFrom(def);
                db.cases.Add(so);
            }
            // Keep the economy instance in sync with GameDefaults if the default constructor is ever changed elsewhere.
            return db;
        }
    }
}
