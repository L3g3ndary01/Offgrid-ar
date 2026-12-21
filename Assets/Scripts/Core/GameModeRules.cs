namespace Offgrid.Core
{
    /// <summary>
    /// Shared rules about game modes: classification, team use, round timer and room player capacity.
    /// Used by the Unity game code and covered by the offline tests.
    /// </summary>
    public static class GameModeRules
    {
        /// <summary>Maximum players in a normal multiplayer room (1 host + 7 clients).</summary>
        public const int MaxCoopPlayers = 8;

        /// <summary>Maximum players in a Zombie Horde room (1 host + 3 clients).</summary>
        public const int MaxZombieHordePlayers = 4;

        public static bool IsPvp(GameMode mode)
        {
            return mode == GameMode.TeamDeathmatch || mode == GameMode.FreeForAll || mode == GameMode.CaptureTheZone;
        }

        public static bool IsCoop(GameMode mode)
        {
            return mode == GameMode.CoopZombieSurvival || mode == GameMode.CoopZombieHorde || mode == GameMode.CoopMission;
        }

        public static bool IsMultiplayer(GameMode mode)
        {
            return IsPvp(mode) || IsCoop(mode);
        }

        public static bool UsesTeams(GameMode mode)
        {
            return mode == GameMode.TeamDeathmatch || mode == GameMode.CaptureTheZone;
        }

        /// <summary>Maximum players in a room for this mode. Zombie Horde holds 4 players; other multiplayer modes hold 8.</summary>
        public static int MaxPlayers(GameMode mode)
        {
            if (mode == GameMode.CoopZombieHorde) return MaxZombieHordePlayers;
            return IsMultiplayer(mode) ? MaxCoopPlayers : 1;
        }

        /// <summary>Endless mode: the levels go on with no final level, and each level is harder than the last. True for the solo and the co-op Zombie Horde.</summary>
        public static bool IsEndless(GameMode mode)
        {
            return mode == GameMode.CoopZombieHorde || mode == GameMode.SoloZombieHorde;
        }

        /// <summary>True when the match counts down from RoundSeconds. Co-op survival and both Zombie Horde modes have no time limit.</summary>
        public static bool HasRoundTimer(GameMode mode)
        {
            return mode == GameMode.TeamDeathmatch || mode == GameMode.FreeForAll || mode == GameMode.CaptureTheZone || mode == GameMode.CoopMission;
        }
    }
}
