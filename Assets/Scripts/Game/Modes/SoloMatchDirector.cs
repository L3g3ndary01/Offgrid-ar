using System;
using System.Collections.Generic;
using Offgrid.Core;
using UnityEngine;

namespace Offgrid.Game
{
    public enum SoloMatchState
    {
        Idle = 0,
        Countdown = 1,
        Playing = 2,
        Ended = 3
    }

    /// <summary>Everything the solo director needs to start a match: mode, difficulty, mission and boundary size.</summary>
    public sealed class SoloMatchSetup
    {
        public GameMode Mode = GameMode.Training;
        public int Difficulty;
        public string MissionId = "";
        public float FieldWidth = Battlefield.DefaultSoloSize;
        public float FieldDepth = Battlefield.DefaultSoloSize;

        public static float PresetSize(int preset, SettingsData settings, out float width, out float depth)
        {
            switch (preset)
            {
                case 1: width = Battlefield.DefaultSmallMpSize; depth = Battlefield.DefaultSmallMpSize; break;
                case 2: width = Battlefield.DefaultLargeMpSize; depth = Battlefield.DefaultLargeMpSize; break;
                case 3:
                    width = settings != null ? settings.CustomBoundaryWidth : 5f;
                    depth = settings != null ? settings.CustomBoundaryDepth : 5f;
                    break;
                default: width = Battlefield.DefaultSoloSize; depth = Battlefield.DefaultSoloSize; break;
            }
            width = Mathf.Clamp(width, Battlefield.MinSize, Battlefield.MaxSize);
            depth = Mathf.Clamp(depth, Battlefield.MinSize, Battlefield.MaxSize);
            return width;
        }
    }

    /// <summary>
    /// Runs every single-player mode offline: Training, Survival, Elimination, Missions, Drone Survival and
    /// Solo Zombie Horde (endless zombie levels). Handles waves, enemy spawning, objectives, score, player death
    /// and the final reward claim.
    /// </summary>
    public sealed class SoloMatchDirector : MonoBehaviour
    {
        public const int EliminationWaveCount = 5;
        public const float TrainingDuration = 90f;
        public const float CountdownSeconds = 3.2f;
        public const int TrainingBatchSize = 3;
        public const int MaxConcurrentEnemies = 9;
        /// <summary>Solo Zombie Horde: zombies alive at the same time for one player.</summary>
        public const int HordeMaxConcurrentEnemies = 12;
        /// <summary>Solo Zombie Horde: seconds between zombie spawns inside a level.</summary>
        public const float HordeSpawnInterval = 0.3f;

        public SoloMatchState State { get; private set; }
        public SoloMatchSetup Setup { get; private set; }
        public int Wave { get; private set; }
        public int Score { get; private set; }
        public int Eliminations { get; private set; }
        public int WavesCleared { get; private set; }
        public float Elapsed { get; private set; }
        public float TimeLeft { get; private set; }
        public bool WaveInProgress { get; private set; }
        public MissionTracker Mission { get; private set; }
        public string BannerText { get; private set; }
        public float BannerTime { get; private set; }
        public int CountdownValue { get; private set; }
        public int Deaths { get; private set; }
        public string EndReason { get; private set; }

        private GameApp _app;
        private readonly List<EnemyType> _spawnQueue = new List<EnemyType>();
        private float _countdown;
        private int _lastCountdownShown = -1;
        private float _spawnTimer;
        private float _spawnInterval = 0.55f;
        private float _interWaveTimer;
        private int _targetsSpawned;

        public int RemainingEnemies
        {
            get { return (_app != null ? _app.Enemies.AliveCount : 0) + _spawnQueue.Count; }
        }

        public int MaxWaves
        {
            get
            {
                if (Setup == null) return 0;
                if (Setup.Mode == GameMode.Elimination) return EliminationWaveCount;
                if (Setup.Mode == GameMode.Missions && Mission != null && Mission.Def.Objective == MissionObjectiveType.SurviveWaves) return Mission.Def.TargetCount;
                return 0;
            }
        }

        public string ObjectiveText
        {
            get
            {
                if (Setup == null) return "";
                switch (Setup.Mode)
                {
                    case GameMode.Training:
                        return "Practice targets  |  Targets down " + Eliminations + "  |  Time " + Mathf.CeilToInt(Mathf.Max(0f, TimeLeft));
                    case GameMode.Survival:
                        return "Survive  |  Wave " + Wave + "  |  Drones " + RemainingEnemies;
                    case GameMode.Elimination:
                        return "Eliminate all drones  |  Wave " + Wave + " / " + EliminationWaveCount + "  |  Drones " + RemainingEnemies;
                    case GameMode.DroneSurvival:
                        return "Survive the swarm  |  Wave " + Wave + "  |  Drones " + RemainingEnemies;
                    case GameMode.SoloZombieHorde:
                        return "ZOMBIE HORDE  |  LEVEL " + Mathf.Max(1, Wave) + "  |  Zombies left " + RemainingEnemies;
                    case GameMode.Missions:
                        if (Mission == null) return "";
                        string text = Mission.ProgressText;
                        if (Mission.IsTimed) text += "  |  Time " + Mathf.CeilToInt(Mathf.Max(0f, Mission.TimeLeft));
                        return text + "  |  Drones " + RemainingEnemies;
                }
                return "";
            }
        }

        public void Init(GameApp app)
        {
            _app = app;
            if (_app != null && _app.PlayerCombat != null) _app.PlayerCombat.Died += OnPlayerDied;
        }

        public void Begin(SoloMatchSetup setup)
        {
            if (setup == null || _app == null) return;
            Setup = setup;
            State = SoloMatchState.Countdown;
            _countdown = CountdownSeconds;
            _lastCountdownShown = -1;
            CountdownValue = 0;
            Score = 0;
            Eliminations = 0;
            WavesCleared = 0;
            Elapsed = 0f;
            Wave = 0;
            Deaths = 0;
            TimeLeft = 0f;
            WaveInProgress = false;
            _interWaveTimer = 0f;
            _spawnQueue.Clear();
            _spawnTimer = 0f;
            _targetsSpawned = 0;
            EndReason = "";
            BannerText = "";
            BannerTime = 0f;

            if (setup.Mode == GameMode.Missions)
            {
                MissionDef def = _app.Catalog.FindMission(setup.MissionId);
                Mission = new MissionTracker(def);
            }
            else
            {
                Mission = null;
            }

            _app.Enemies.DespawnAll();
            _app.Equipment.ClearDeployed();
            _app.Equipment.ResetCooldownsForMatch();
            _app.PlayerCombat.ResetForMatch();
            _app.Weapons.RefillAll();
            Banner("GET READY", 1.1f);
            if (_app.Audio != null) _app.Audio.Play(SoundId.UiClick, 0.5f);
        }

        /// <summary>Aborts the current match without rewards (back to menu / host left).</summary>
        public void Cancel()
        {
            State = SoloMatchState.Idle;
            WaveInProgress = false;
            _spawnQueue.Clear();
            BannerText = "";
            BannerTime = 0f;
            if (_app != null)
            {
                if (_app.Enemies != null) _app.Enemies.DespawnAll();
                if (_app.Equipment != null) _app.Equipment.ClearDeployed();
            }
        }

        private void Banner(string text, float duration)
        {
            BannerText = text ?? "";
            BannerTime = duration;
        }

        private EnemyDef EnemyDefForType(EnemyType type)
        {
            if (_app == null || _app.Catalog == null) return null;
            for (int i = 0; i < _app.Catalog.Enemies.Count; i++)
            {
                if (_app.Catalog.Enemies[i].Type == type) return _app.Catalog.Enemies[i];
            }
            return null;
        }

        private void Update()
        {
            if (_app == null) return;
            float dt = Time.deltaTime;
            if (BannerTime > 0f) BannerTime = Mathf.Max(0f, BannerTime - dt);

            if (State == SoloMatchState.Countdown)
            {
                _countdown -= dt;
                int shown = _countdown > 0.2f ? Mathf.CeilToInt(_countdown - 0.2f) : 0;
                if (shown != _lastCountdownShown)
                {
                    _lastCountdownShown = shown;
                    CountdownValue = shown;
                    if (shown > 0)
                    {
                        Banner(shown.ToString(), 0.9f);
                        if (_app.Audio != null) _app.Audio.Play(SoundId.Countdown, 0.7f);
                    }
                    else
                    {
                        Banner("GO", 0.8f);
                        if (_app.Audio != null) _app.Audio.Play(SoundId.WaveStart, 0.7f);
                    }
                }
                if (_countdown <= 0f)
                {
                    State = SoloMatchState.Playing;
                    BeginPlay();
                }
                return;
            }

            if (State != SoloMatchState.Playing) return;

            Elapsed += dt;

            if (Mission != null)
            {
                Mission.Tick(dt);
                if (Mission.Failed)
                {
                    Finish(false, true, "Time expired.");
                    return;
                }
                if (Mission.Completed)
                {
                    Finish(true, true, "Mission complete.");
                    return;
                }
            }

            if (Setup.Mode == GameMode.Training)
            {
                TimeLeft = Mathf.Max(0f, TrainingDuration - Elapsed);
                if (Elapsed >= TrainingDuration)
                {
                    Finish(false, true, "Training complete.");
                    return;
                }
            }

            if (WaveInProgress)
            {
                int maxConcurrent = Setup.Mode == GameMode.SoloZombieHorde ? HordeMaxConcurrentEnemies : MaxConcurrentEnemies;
                if (_spawnQueue.Count > 0 && _app.Enemies.AliveCount < maxConcurrent)
                {
                    _spawnTimer -= dt;
                    int guard = 0;
                    while (_spawnTimer <= 0f && _spawnQueue.Count > 0 && _app.Enemies.AliveCount < maxConcurrent && guard < 4)
                    {
                        SpawnNext();
                        _spawnTimer += _spawnInterval;
                        guard++;
                    }
                }
                if (_spawnQueue.Count == 0 && _app.Enemies.AliveCount == 0)
                {
                    OnWaveCleared();
                }
            }
            else
            {
                _interWaveTimer -= dt;
                if (_interWaveTimer <= 0f)
                {
                    StartWave(Wave + 1);
                }
            }
        }

        private void BeginPlay()
        {
            Elapsed = 0f;
            if (Setup.Mode == GameMode.Training) TimeLeft = TrainingDuration;
            StartWave(1);
        }

        private void StartWave(int waveNumber)
        {
            Wave = waveNumber;
            _spawnQueue.Clear();
            BuildQueue(waveNumber);
            WaveInProgress = true;
            bool horde = Setup.Mode == GameMode.SoloZombieHorde;
            _spawnTimer = horde ? HordeSpawnInterval : 0.35f;
            _spawnInterval = horde ? HordeSpawnInterval : (Setup.Mode == GameMode.DroneSurvival ? 0.4f : 0.55f);
            if (Setup.Mode == GameMode.Training) Banner("TRAINING", 1.2f);
            else Banner((horde ? "LEVEL " : "WAVE ") + waveNumber, 1.4f);
            if (_app.Audio != null) _app.Audio.Play(SoundId.WaveStart, 0.55f);
        }

        private void BuildQueue(int wave)
        {
            if (Setup.Mode == GameMode.Training)
            {
                for (int i = 0; i < TrainingBatchSize; i++) _spawnQueue.Add(EnemyType.ScoutDrone);
                return;
            }
            if (Setup.Mode == GameMode.Missions && Mission != null)
            {
                MissionDef def = Mission.Def;
                if (def.Objective == MissionObjectiveType.EliminateType)
                {
                    int remainingTargets = Mathf.Max(0, def.TargetCount - _targetsSpawned);
                    if (remainingTargets > 0)
                    {
                        _spawnQueue.Add(def.TargetEnemyType);
                        if (remainingTargets > 1) _spawnQueue.Add(def.TargetEnemyType);
                        _spawnQueue.Add(EnemyType.ScoutDrone);
                        _spawnQueue.Add(EnemyType.ScoutDrone);
                        if (Setup.Difficulty >= 1 || wave >= 3) _spawnQueue.Add(EnemyType.CombatDrone);
                    }
                    else
                    {
                        _spawnQueue.Add(EnemyType.ScoutDrone);
                        _spawnQueue.Add(EnemyType.ScoutDrone);
                        if (Setup.Difficulty >= 1) _spawnQueue.Add(EnemyType.CombatDrone);
                    }
                    return;
                }
                _spawnQueue.AddRange(Mission.BuildMissionWave(wave));
                return;
            }
            _spawnQueue.AddRange(CombatMath.BuildWave(Setup.Mode, wave));
        }

        private void SpawnNext()
        {
            if (_spawnQueue.Count == 0) return;
            EnemyType type = _spawnQueue[0];
            _spawnQueue.RemoveAt(0);
            EnemyDef def = EnemyDefForType(type);
            if (def == null) return;
            if (Setup.Mode == GameMode.Missions && Mission != null && Mission.Def.Objective == MissionObjectiveType.EliminateType && type == Mission.Def.TargetEnemyType)
                _targetsSpawned++;
            bool horde = Setup.Mode == GameMode.SoloZombieHorde;
            // Drone Survival: scout drones rush. Solo Zombie Horde: walkers, runners and brutes rush in melee; spitters stay at range.
            bool rusher = (Setup.Mode == GameMode.DroneSurvival && type == EnemyType.ScoutDrone)
                || (horde && CombatMath.IsZombieType(type) && type != EnemyType.ZombieSpitter);
            bool passive = Setup.Mode == GameMode.Training;
            Vector3 pos = PickSpawnPoint(rusher);
            _app.Enemies.Spawn(def, pos, Wave, Setup.Difficulty, rusher, passive, OnEnemyKilled, horde);
        }

        private Vector3 PickSpawnPoint(bool rusher)
        {
            Vector3 playerGround = _app.Rig.GroundPosition;
            float groundY = _app.Field.IsPlaced ? _app.Field.GroundY : 0f;
            float minDist = rusher ? 4.0f : 3.0f;
            Vector3 result;
            if (_app.Field.IsPlaced)
            {
                float margin = Mathf.Min(0.8f, _app.Field.Width * 0.2f);
                result = _app.Field.RandomPointInside(margin, _app.Rng, playerGround, minDist);
            }
            else
            {
                Vector3 forward = _app.Rig.FlatForward;
                Vector3 right = _app.Rig.FlatRight;
                float side = _app.Rng.Range(-4f, 4f);
                float ahead = _app.Rng.Range(2.5f, 7f);
                result = playerGround + forward * ahead + right * side;
            }
            result.y = groundY;
            return result;
        }

        private void OnEnemyKilled(EnemyController enemy, DamageInfo info)
        {
            if (State != SoloMatchState.Playing || enemy == null || enemy.Def == null) return;
            if (info.SourceId == "system" && !info.FromPlayer && info.IsArea && string.IsNullOrEmpty(info.SourceId)) return;
            Eliminations++;
            Score += Mathf.Max(0, enemy.Def.Score);
            if (Mission != null)
            {
                bool done = Mission.OnElimination(enemy.Type, enemy.Def.Score);
                if (done || Mission.Completed)
                {
                    Finish(true, true, "Mission complete.");
                    return;
                }
            }
        }

        private void OnWaveCleared()
        {
            WaveInProgress = false;
            if (Setup.Mode != GameMode.Training) WavesCleared++;
            if (_app.Audio != null) _app.Audio.Play(SoundId.UiConfirm, 0.5f);

            if (Setup.Mode == GameMode.Training)
            {
                Banner("REINFORCEMENTS", 1.0f);
                _interWaveTimer = 1.0f;
                return;
            }

            Banner((Setup.Mode == GameMode.SoloZombieHorde ? "LEVEL " : "WAVE ") + Wave + " CLEARED", 1.6f);

            if (Setup.Mode == GameMode.Elimination && Wave >= EliminationWaveCount)
            {
                Finish(true, true, "All waves eliminated.");
                return;
            }
            if (Mission != null)
            {
                bool done = Mission.OnWaveCleared(Wave);
                if (done || Mission.Completed)
                {
                    Finish(true, true, "Mission complete.");
                    return;
                }
            }
            _interWaveTimer = Setup.Mode == GameMode.Elimination ? 1.8f : 2.4f;
        }

        private void OnPlayerDied(DamageInfo info)
        {
            if (State != SoloMatchState.Playing) return;
            Deaths++;
            Finish(false, true, Setup.Mode == GameMode.SoloZombieHorde ? "The horde overwhelmed you." : "You were destroyed.");
        }

        private void Finish(bool won, bool completed, string reason)
        {
            if (State == SoloMatchState.Ended) return;
            State = SoloMatchState.Ended;
            EndReason = reason ?? "";
            WaveInProgress = false;
            _spawnQueue.Clear();
            EndReason = reason;
            if (_app.Audio != null) _app.Audio.Play(won ? SoundId.Victory : SoundId.Defeat, 0.75f);

            var input = new MatchResultInput
            {
                MatchId = Guid.NewGuid().ToString("N"),
                Mode = Setup.Mode,
                Difficulty = Setup.Difficulty,
                Completed = completed,
                Won = won,
                Eliminations = Eliminations,
                Deaths = Deaths,
                WavesCleared = WavesCleared,
                DurationSeconds = Elapsed,
                Score = Score,
                MissionId = Setup.Mode == GameMode.Missions ? (Setup.MissionId ?? "") : ""
            };

            _app.Enemies.DespawnAll();
            _app.Equipment.ClearDeployed();
            _app.OnMatchFinished(input, EndReason);
        }
    }
}
