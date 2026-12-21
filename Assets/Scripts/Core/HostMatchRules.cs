using System.Collections.Generic;

namespace Offgrid.Core
{
    /// <summary>
    /// Per-player state that belongs to one match. It resets at every match start, including a rematch.
    /// Name, team, READY, ALIGN and the connection are room state and stay as they are between rematches.
    /// </summary>
    public class HostPlayerMatchState
    {
        public bool InMatch;
        public bool Alive = true;
        public float Health = HostMatchRules.StartingHealth;
        public float MaxHealth = HostMatchRules.StartingHealth;
        public int Score;
        public int Kills;
        public int Deaths;
        public float RespawnAt;
        public float HealPending;
        public float HealRate;
        public float LastFireAt = HostMatchRules.LastActionAtStart;
        public float LastEquipAt = HostMatchRules.LastActionAtStart;
    }

    /// <summary>Room values that reset at the start of every match, including a rematch.</summary>
    public struct HostMatchStart
    {
        public GameMode Mode;
        public int Difficulty;
        public string MatchId;
        public float ElapsedSeconds;
        public int Wave;
        public int WavesCleared;
        public bool WaveActive;
        public float RoundTimeLeft;
        public int ZoneHolder;
        public float ZoneProgress;
        public float ZonePoints0;
        public float ZonePoints1;
        public int SpawnedCounter;
    }

    /// <summary>
    /// Host match rules shared by the multiplayer host simulation and the offline tests:
    /// room capacity (the 4th/5th player rule), co-op down and revive rules, and the match / rematch reset.
    /// </summary>
    public static class HostMatchRules
    {
        public const float StartingHealth = 100f;
        /// <summary>"No shot yet" / "no equipment used yet" match time written at match start.</summary>
        public const float LastActionAtStart = -99f;
        public const int StartWave = 0;
        public const int StartWavesCleared = 0;
        public const int NoZoneHolder = -1;
        public const string AllPlayersDownReason = "All operators are down.";

        // ---- room capacity (join approval)

        /// <summary>Maximum players in the room for this mode (Zombie Horde 4, other multiplayer modes 8, solo modes 1).</summary>
        public static int RoomCapacity(GameMode mode)
        {
            return GameModeRules.MaxPlayers(mode);
        }

        /// <summary>
        /// Checks a normal join request against the room capacity. Pending joins are approved clients that
        /// have not spawned their player yet, so two joins at the same moment cannot both take the last slot.
        /// A Zombie Horde room refuses the 5th player with "The room is full (4 players).".
        /// </summary>
        public static bool CanJoin(GameMode mode, int playersInRoom, int pendingJoins, int connectedPlayers, out string reason)
        {
            int capacity = RoomCapacity(mode);
            if (playersInRoom + pendingJoins >= capacity || connectedPlayers >= capacity)
            {
                reason = "The room is full (" + capacity + " players).";
                return false;
            }
            reason = "";
            return true;
        }

        // ---- co-op down / revive

        /// <summary>True when a cleared wave / level revives all downed players: Co-op Zombie Survival and the endless Zombie Horde.</summary>
        public static bool RevivesDownedOnWaveClear(GameMode mode)
        {
            return mode == GameMode.CoopZombieSurvival || mode == GameMode.CoopZombieHorde;
        }

        /// <summary>Players still standing for the down rule: in the match and alive. The host marks disconnected players as not alive.</summary>
        public static int StandingPlayers(IEnumerable<HostPlayerMatchState> players)
        {
            int standing = 0;
            if (players == null) return 0;
            foreach (HostPlayerMatchState p in players)
            {
                if (p != null && p.InMatch && p.Alive) standing++;
            }
            return standing;
        }

        /// <summary>Co-op loss rule: the run ends when no player is left standing.</summary>
        public static bool CoopRunEnds(GameMode mode, int standingPlayers)
        {
            return GameModeRules.IsCoop(mode) && standingPlayers <= 0;
        }

        /// <summary>
        /// After a cleared wave / level: true when the co-op run is won (Zombie Survival only, all waves cleared).
        /// The endless Zombie Horde has no final level and never ends this way.
        /// </summary>
        public static bool SurvivalWon(GameMode mode, int wavesCleared, int waveCount)
        {
            return mode == GameMode.CoopZombieSurvival && waveCount > 0 && wavesCleared >= waveCount;
        }

        // ---- match start / rematch reset

        /// <summary>Round time at match start: roundSeconds when the mode has a round timer, otherwise 0.</summary>
        public static float RoundTimeFor(GameMode mode, float roundSeconds)
        {
            return GameModeRules.HasRoundTimer(mode) ? roundSeconds : 0f;
        }

        /// <summary>Enemy wave count for the match setup (survival waves for Co-op Zombie Survival, 0 for endless / other modes).</summary>
        public static int WaveCountFor(GameMode mode, int survivalWaves)
        {
            return mode == GameMode.CoopZombieSurvival ? survivalWaves : 0;
        }

        /// <summary>
        /// Fresh room values for a match start or a rematch: same lobby mode and difficulty, new match id,
        /// zeroed elapsed time, wave counter, cleared waves, zone capture and enemy counter, and a full round timer.
        /// </summary>
        public static HostMatchStart BeginMatch(GameMode mode, int difficulty, string matchId, float roundSeconds)
        {
            HostMatchStart start = new HostMatchStart();
            start.Mode = mode;
            start.Difficulty = difficulty;
            start.MatchId = matchId ?? "";
            start.ElapsedSeconds = 0f;
            start.Wave = StartWave;
            start.WavesCleared = StartWavesCleared;
            start.WaveActive = false;
            start.RoundTimeLeft = RoundTimeFor(mode, roundSeconds);
            start.ZoneHolder = NoZoneHolder;
            start.ZoneProgress = 0f;
            start.ZonePoints0 = 0f;
            start.ZonePoints1 = 0f;
            start.SpawnedCounter = 0;
            return start;
        }

        /// <summary>
        /// Resets one player for a match or rematch: in the match, alive, full health, zero score / eliminations / deaths,
        /// no respawn timer, no pending heal and no recent shot or equipment use.
        /// Team, READY, ALIGN and the connection are not part of this state and stay unchanged.
        /// </summary>
        public static void ResetPlayerForMatch(HostPlayerMatchState player)
        {
            if (player == null) return;
            player.InMatch = true;
            player.Alive = true;
            player.Health = StartingHealth;
            player.MaxHealth = StartingHealth;
            player.Score = 0;
            player.Kills = 0;
            player.Deaths = 0;
            player.RespawnAt = 0f;
            player.HealPending = 0f;
            player.HealRate = 0f;
            player.LastFireAt = LastActionAtStart;
            player.LastEquipAt = LastActionAtStart;
        }
    }
}
