using System.Collections.Generic;
using Offgrid.Core;

namespace Offgrid.Game
{
    /// <summary>Sent by a client during connection approval. The host checks it before accepting the player.</summary>
    public sealed class JoinRequest
    {
        public string Name = "Operator";
        public string PlayerId = "";
        public int ProtocolVersion = MultiplayerSession.ProtocolVersion;
    }

    /// <summary>Lobby state pushed from the host to every client after each change.</summary>
    public sealed class LobbyPlayerInfo
    {
        public ulong ClientId;
        public string Name = "Operator";
        public int Team;
        public bool Ready;
        public bool AlignReady;
        public float AlignQuality;
        public bool Connected = true;
        public bool InMatch;
        public int Score;
        public int Eliminations;
        public int Deaths;
    }

    public sealed class LobbySnapshot
    {
        public string RoomCode = "";
        public string RoomName = "";
        public string HostName = "";
        public string Phase = "lobby";
        public GameMode Mode = GameMode.TeamDeathmatch;
        public int Difficulty;
        public float FieldWidth = 5f;
        public float FieldDepth = 5f;
        public int MaxPlayers = 8;
        public string Message = "";
        public List<LobbyPlayerInfo> Players = new List<LobbyPlayerInfo>();
    }

    /// <summary>Configuration sent to clients when the host starts a match.</summary>
    public sealed class MultiplayerMatchConfig
    {
        public string MatchId = "";
        public GameMode Mode = GameMode.TeamDeathmatch;
        public int Difficulty;
        public float FieldWidth = 5f;
        public float FieldDepth = 5f;
        public int WaveCount;
        public string ObjectiveText = "";
    }

    /// <summary>Short match event broadcast by the host (tracer, explosion, wave banner, kill feed, zone state).</summary>
    public sealed class NetEvent
    {
        public string Kind = "";
        public ulong ClientId;
        public int A;
        public int B;
        public int C;
        public float X, Y, Z;
        public float X2, Y2, Z2;
        public string Text = "";
    }

    /// <summary>One player's authoritative result, computed by the host when the match ends.</summary>
    public sealed class PlayerResultEntry
    {
        public ulong ClientId;
        public MatchResultInput Result = new MatchResultInput();
    }

    public sealed class MatchResultsEnvelope
    {
        public string Reason = "";
        public List<PlayerResultEntry> Entries = new List<PlayerResultEntry>();
    }
}
