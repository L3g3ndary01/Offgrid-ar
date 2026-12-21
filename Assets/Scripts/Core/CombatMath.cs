using System;
using System.Collections.Generic;

namespace Offgrid.Core
{
    /// <summary>Shared combat and difficulty formulas. Used by both the Unity combat code and the tests.</summary>
    public static class CombatMath
    {
        public const int MaxEnemiesPerWave = 14;

        /// <summary>Weapon damage after range falloff. Returns 0 beyond maximum range.</summary>
        public static float EffectiveDamage(WeaponDef def, float distance)
        {
            if (def == null) return 0f;
            if (distance < 0f) distance = 0f;
            if (distance > def.Range) return 0f;
            if (def.FalloffStart <= 0f || distance <= def.FalloffStart) return def.Damage;
            float span = def.Range - def.FalloffStart;
            if (span <= 0.001f) return def.Damage * def.MinDamageMultiplier;
            float t = (distance - def.FalloffStart) / span;
            if (t > 1f) t = 1f;
            return def.Damage * (1f - (1f - def.MinDamageMultiplier) * t);
        }

        public static float EnemyHealthMultiplier(int wave)
        {
            if (wave < 1) wave = 1;
            return Math.Min(4f, 1f + 0.12f * (wave - 1));
        }

        public static float EnemyDamageMultiplier(int wave)
        {
            if (wave < 1) wave = 1;
            return Math.Min(2.5f, 1f + 0.06f * (wave - 1));
        }

        public static int EnemyCountForWave(int wave)
        {
            if (wave < 1) wave = 1;
            return Math.Min(MaxEnemiesPerWave, 3 + wave * 2);
        }

        public static float DifficultyHealthMultiplier(EconomyConfig config, int difficulty)
        {
            return Pick(config != null ? config.DifficultyEnemyHealthMultipliers : null, difficulty, 1f);
        }

        public static float DifficultyDamageMultiplier(EconomyConfig config, int difficulty)
        {
            return Pick(config != null ? config.DifficultyEnemyDamageMultipliers : null, difficulty, 1f);
        }

        public static float DifficultyCoinMultiplier(EconomyConfig config, int difficulty)
        {
            return Pick(config != null ? config.DifficultyCoinMultipliers : null, difficulty, 1f);
        }

        private static float Pick(float[] values, int index, float fallback)
        {
            if (values == null || values.Length == 0) return fallback;
            if (index < 0) index = 0;
            if (index >= values.Length) index = values.Length - 1;
            return values[index];
        }

        public static string DifficultyName(int difficulty)
        {
            switch (difficulty)
            {
                case 0: return "Recruit";
                case 1: return "Veteran";
                case 2: return "Elite";
                default: return "Veteran";
            }
        }

        /// <summary>Final health of an enemy: base * wave scaling * difficulty scaling.</summary>
        public static float ScaledEnemyHealth(EnemyDef def, int wave, int difficulty, EconomyConfig config)
        {
            if (def == null) return 1f;
            return (float)Math.Round(def.MaxHealth * EnemyHealthMultiplier(wave) * DifficultyHealthMultiplier(config, difficulty), 1);
        }

        public static float ScaledEnemyDamage(EnemyDef def, int wave, int difficulty, EconomyConfig config)
        {
            if (def == null) return 0f;
            return (float)Math.Round(def.Damage * EnemyDamageMultiplier(wave) * DifficultyDamageMultiplier(config, difficulty), 1);
        }

        public static float ScaledEnemySpeed(EnemyDef def, int wave)
        {
            if (def == null) return 0f;
            float bonus = Math.Min(0.5f, 0.03f * Math.Max(0, wave - 1));
            return def.MoveSpeed * (1f + bonus);
        }

        /// <summary>Deterministic enemy composition for a wave. The director spawns these in order, spaced over time.</summary>
        public static List<EnemyType> BuildWave(GameMode mode, int wave)
        {
            if (wave < 1) wave = 1;
            var list = new List<EnemyType>();
            switch (mode)
            {
                case GameMode.Elimination:
                    BuildEliminationWave(wave, list);
                    return list;
                case GameMode.DroneSurvival:
                case GameMode.CoopZombieSurvival:
                    BuildRusherWave(wave, list);
                    return list;
                case GameMode.Survival:
                case GameMode.Missions:
                case GameMode.CoopMission:
                    BuildSurvivalWave(wave, list);
                    return list;
                case GameMode.Training:
                    list.Add(EnemyType.ScoutDrone);
                    list.Add(EnemyType.ScoutDrone);
                    list.Add(EnemyType.ScoutDrone);
                    return list;
                default:
                    return list;
            }
        }

        private static void BuildSurvivalWave(int wave, List<EnemyType> list)
        {
            int total = EnemyCountForWave(wave);
            int heavy = wave >= 4 ? Math.Min(3, wave / 3) : 0;
            int elite = wave >= 7 ? Math.Min(2, (wave - 5) / 2) : 0;
            int combat = wave >= 2 ? Math.Min(total - heavy - elite, 1 + wave / 2) : 0;
            if (combat < 0) combat = 0;
            int scout = total - heavy - elite - combat;
            if (scout < 0) scout = 0;
            for (int i = 0; i < scout; i++) list.Add(EnemyType.ScoutDrone);
            for (int i = 0; i < combat; i++) list.Add(EnemyType.CombatDrone);
            for (int i = 0; i < heavy; i++) list.Add(EnemyType.HeavyDrone);
            for (int i = 0; i < elite; i++) list.Add(EnemyType.EliteDrone);
            // Interleave so heavy and elite units arrive later in the wave.
            Interleave(list);
        }

        private static void BuildRusherWave(int wave, List<EnemyType> list)
        {
            int rushers = Math.Min(10, 2 + wave * 2);
            int combat = wave >= 3 ? Math.Min(3, wave / 3) : 0;
            int heavy = wave % 4 == 0 ? 1 : (wave >= 8 ? 2 : 0);
            int elite = wave % 6 == 0 ? 1 : 0;
            for (int i = 0; i < rushers; i++) list.Add(EnemyType.ScoutDrone);
            for (int i = 0; i < combat; i++) list.Add(EnemyType.CombatDrone);
            for (int i = 0; i < heavy; i++) list.Add(EnemyType.HeavyDrone);
            for (int i = 0; i < elite; i++) list.Add(EnemyType.EliteDrone);
            if (list.Count > MaxEnemiesPerWave) list.RemoveRange(MaxEnemiesPerWave, list.Count - MaxEnemiesPerWave);
        }

        private static void BuildEliminationWave(int wave, List<EnemyType> list)
        {
            switch (wave)
            {
                case 1:
                    Add(list, EnemyType.ScoutDrone, 4);
                    break;
                case 2:
                    Add(list, EnemyType.ScoutDrone, 3);
                    Add(list, EnemyType.CombatDrone, 2);
                    break;
                case 3:
                    Add(list, EnemyType.ScoutDrone, 2);
                    Add(list, EnemyType.CombatDrone, 2);
                    Add(list, EnemyType.HeavyDrone, 1);
                    break;
                case 4:
                    Add(list, EnemyType.CombatDrone, 3);
                    Add(list, EnemyType.HeavyDrone, 2);
                    break;
                default:
                    Add(list, EnemyType.CombatDrone, 2);
                    Add(list, EnemyType.HeavyDrone, 2);
                    Add(list, EnemyType.EliteDrone, 1);
                    break;
            }
        }

        private static void Add(List<EnemyType> list, EnemyType type, int count)
        {
            for (int i = 0; i < count; i++) list.Add(type);
        }

        private static void Interleave(List<EnemyType> list)
        {
            // Move the heaviest units to the back while keeping light units first.
            list.Sort(delegate(EnemyType a, EnemyType b) { return ((int)a).CompareTo((int)b); });
        }
    }
}
