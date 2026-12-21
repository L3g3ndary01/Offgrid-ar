using System;
using System.Collections.Generic;

namespace Offgrid.Core
{
    /// <summary>Tracks progress of one mission objective. Pure logic, driven by the solo match director.</summary>
    public sealed class MissionTracker
    {
        public MissionDef Def { get; private set; }
        public int Progress { get; private set; }
        public float TimeLeft { get; private set; }
        public float Elapsed { get; private set; }
        public bool Completed { get; private set; }
        public bool Failed { get; private set; }

        public MissionTracker(MissionDef def)
        {
            Def = def ?? new MissionDef { Id = "none", DisplayName = "Mission", TargetCount = 1, TimeLimitSeconds = 0f };
            TimeLeft = Def.TimeLimitSeconds > 0f ? Def.TimeLimitSeconds : 0f;
        }

        public bool IsTimed { get { return Def.TimeLimitSeconds > 0f; } }

        public float ProgressNormalized
        {
            get
            {
                if (Def.TargetCount <= 0) return 1f;
                return SaveValidator.Clamp01((float)Progress / Def.TargetCount);
            }
        }

        public string ProgressText
        {
            get
            {
                if (Completed) return "COMPLETE";
                if (Failed) return "FAILED";
                switch (Def.Objective)
                {
                    case MissionObjectiveType.EliminateCount:
                        return "Eliminated " + Progress + " / " + Def.TargetCount;
                    case MissionObjectiveType.EliminateType:
                        return "Targets destroyed " + Progress + " / " + Def.TargetCount;
                    case MissionObjectiveType.SurviveWaves:
                        return "Waves survived " + Progress + " / " + Def.TargetCount;
                    case MissionObjectiveType.ReachScore:
                        return "Score " + Progress + " / " + Def.TargetCount;
                }
                return Progress + " / " + Def.TargetCount;
            }
        }

        public void Tick(float deltaSeconds)
        {
            if (Completed || Failed || deltaSeconds <= 0f) return;
            Elapsed += deltaSeconds;
            if (IsTimed)
            {
                TimeLeft -= deltaSeconds;
                if (TimeLeft <= 0f)
                {
                    TimeLeft = 0f;
                    if (!Completed) Failed = true;
                }
            }
        }

        /// <summary>Call when the player (or team) eliminates an enemy. Returns true when this call completed the mission.</summary>
        public bool OnElimination(EnemyType type, int score)
        {
            if (Completed || Failed) return false;
            bool progressed = false;
            switch (Def.Objective)
            {
                case MissionObjectiveType.EliminateCount:
                    Progress++;
                    progressed = true;
                    break;
                case MissionObjectiveType.EliminateType:
                    if (type == Def.TargetEnemyType) { Progress++; progressed = true; }
                    break;
                case MissionObjectiveType.ReachScore:
                    if (score > 0) { Progress += score; progressed = true; }
                    break;
            }
            if (progressed && Progress >= Def.TargetCount)
            {
                Progress = Def.TargetCount;
                Completed = true;
                return true;
            }
            return false;
        }

        /// <summary>Call when a wave is cleared. Returns true when this call completed the mission.</summary>
        public bool OnWaveCleared(int waveNumber)
        {
            if (Completed || Failed) return false;
            if (Def.Objective == MissionObjectiveType.SurviveWaves)
            {
                if (waveNumber > Progress) Progress = waveNumber;
                if (Progress >= Def.TargetCount)
                {
                    Progress = Def.TargetCount;
                    Completed = true;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Does this enemy type count towards the objective? Escorts still spawn and must be fought.</summary>
        public bool IsTargetEnemy(EnemyType type)
        {
            if (Def.Objective == MissionObjectiveType.EliminateType) return type == Def.TargetEnemyType;
            return true;
        }

        /// <summary>Enemy composition for a mission wave. Escorts differ from the objective so not every kill counts.</summary>
        public List<EnemyType> BuildMissionWave(int wave)
        {
            if (wave < 1) wave = 1;
            var list = new List<EnemyType>();
            switch (Def.Objective)
            {
                case MissionObjectiveType.EliminateType:
                    if (Def.TargetEnemyType == EnemyType.HeavyDrone)
                    {
                        list.Add(EnemyType.CombatDrone);
                        list.Add(EnemyType.HeavyDrone);
                        list.Add(EnemyType.ScoutDrone);
                    }
                    else if (Def.TargetEnemyType == EnemyType.EliteDrone)
                    {
                        list.Add(EnemyType.ScoutDrone);
                        list.Add(EnemyType.CombatDrone);
                        list.Add(EnemyType.EliteDrone);
                        list.Add(EnemyType.ScoutDrone);
                    }
                    else
                    {
                        list.Add(Def.TargetEnemyType);
                        list.Add(EnemyType.ScoutDrone);
                    }
                    break;
                case MissionObjectiveType.EliminateCount:
                    if (wave == 1 || wave == 2) { list.Add(EnemyType.ScoutDrone); list.Add(EnemyType.ScoutDrone); list.Add(EnemyType.CombatDrone); }
                    else { list.Add(EnemyType.ScoutDrone); list.Add(EnemyType.CombatDrone); list.Add(EnemyType.CombatDrone); }
                    break;
                case MissionObjectiveType.ReachScore:
                    if (wave % 3 == 0) { list.Add(EnemyType.HeavyDrone); list.Add(EnemyType.CombatDrone); list.Add(EnemyType.ScoutDrone); }
                    else { list.Add(EnemyType.ScoutDrone); list.Add(EnemyType.CombatDrone); list.Add(EnemyType.ScoutDrone); }
                    break;
                case MissionObjectiveType.SurviveWaves:
                default:
                    return CombatMath.BuildWave(GameMode.Survival, wave);
            }
            return list;
        }
    }
}
