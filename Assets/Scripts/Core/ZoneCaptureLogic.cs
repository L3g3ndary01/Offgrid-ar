using System;
using System.Collections.Generic;

namespace Offgrid.Core
{
    /// <summary>2D point on the battlefield plane (X = right, Z = forward), in metres from the field centre.</summary>
    public struct Vec2
    {
        public float X;
        public float Z;

        public Vec2(float x, float z) { X = x; Z = z; }

        public static float Distance(Vec2 a, Vec2 b)
        {
            float dx = a.X - b.X;
            float dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }

    public sealed class CaptureZone
    {
        public int Index;
        public Vec2 Center;
        public float Radius = 1.6f;
        /// <summary>0 = neutral, 1 = team 1, 2 = team 2.</summary>
        public int OwnerTeam;
        /// <summary>-1 (fully team 2) .. +1 (fully team 1).</summary>
        public float Control;
    }

    /// <summary>Host-authoritative Capture the Zone scoring. Works for teams (1 vs 2) or free-for-all team colors.</summary>
    public sealed class ZoneCaptureMatch
    {
        public List<CaptureZone> Zones = new List<CaptureZone>();
        public int ScoreTeam1;
        public int ScoreTeam2;
        public float TimeLeft;
        public float CaptureSeconds = 3f;
        public int PointsPerSecondPerZone = 2;
        public int ScoreToWin = 250;
        public int KillScore = 10;
        public int Team1Kills;
        public int Team2Kills;
        private float _team1ScoreFraction;
        private float _team2ScoreFraction;

        public ZoneCaptureMatch(int zoneCount, float fieldHalfWidth, float matchSeconds)
        {
            TimeLeft = matchSeconds;
            if (zoneCount < 1) zoneCount = 1;
            if (zoneCount > 5) zoneCount = 5;
            float usable = Math.Max(1f, fieldHalfWidth - 1.5f);
            for (int i = 0; i < zoneCount; i++)
            {
                float t = zoneCount == 1 ? 0.5f : (float)i / (zoneCount - 1);
                float x = (t * 2f - 1f) * usable * 0.65f;
                Zones.Add(new CaptureZone { Index = i, Center = new Vec2(x, 0f), Radius = 1.6f });
            }
        }

        public bool IsFinished
        {
            get { return TimeLeft <= 0f || ScoreTeam1 >= ScoreToWin || ScoreTeam2 >= ScoreToWin; }
        }

        public int WinnerTeam
        {
            get
            {
                if (ScoreTeam1 > ScoreTeam2) return 1;
                if (ScoreTeam2 > ScoreTeam1) return 2;
                return 0;
            }
        }

        /// <summary>
        /// Advances one tick. Presence delegates return true when at least one living player of that team
        /// stands inside the zone with the given index.
        /// </summary>
        public void Tick(float dt, Func<int, bool> team1Present, Func<int, bool> team2Present)
        {
            if (dt <= 0f || IsFinished) return;
            TimeLeft -= dt;
            for (int i = 0; i < Zones.Count; i++)
            {
                var zone = Zones[i];
                bool t1 = team1Present != null && team1Present(i);
                bool t2 = team2Present != null && team2Present(i);
                float step = dt / Math.Max(0.1f, CaptureSeconds);
                if (t1 && !t2) zone.Control = Math.Min(1f, zone.Control + step);
                else if (t2 && !t1) zone.Control = Math.Max(-1f, zone.Control - step);
                else if (!t1 && !t2)
                {
                    // Neutral presence slowly decays toward the current owner's side; owners keep control.
                    if (zone.Control > 0f && zone.OwnerTeam != 1) zone.Control = Math.Max(0.5f, zone.Control - step * 0.5f);
                    else if (zone.Control < 0f && zone.OwnerTeam != 2) zone.Control = Math.Min(-0.5f, zone.Control + step * 0.5f);
                }
                if (zone.Control >= 1f) { zone.Control = 1f; zone.OwnerTeam = 1; }
                else if (zone.Control <= -1f) { zone.Control = -1f; zone.OwnerTeam = 2; }
                else if (zone.Control > -1f && zone.Control < 1f)
                {
                    // Contested zone flips to neutral when pushed past the middle.
                    if (zone.Control <= 0f && zone.OwnerTeam == 1) zone.OwnerTeam = 0;
                    if (zone.Control >= 0f && zone.OwnerTeam == 2) zone.OwnerTeam = 0;
                }
            }
            AddControlScore(dt);
            if (TimeLeft < 0f) TimeLeft = 0f;
        }

        private void AddControlScore(float dt)
        {
            int team1Zones = 0, team2Zones = 0;
            for (int i = 0; i < Zones.Count; i++)
            {
                if (Zones[i].OwnerTeam == 1) team1Zones++;
                else if (Zones[i].OwnerTeam == 2) team2Zones++;
            }
            // Fractional points accumulate in floats so slow tick rates still pay the full rate.
            _team1ScoreFraction += team1Zones * PointsPerSecondPerZone * dt;
            _team2ScoreFraction += team2Zones * PointsPerSecondPerZone * dt;
            if (_team1ScoreFraction >= 1f)
            {
                int whole = (int)_team1ScoreFraction;
                ScoreTeam1 += whole;
                _team1ScoreFraction -= whole;
            }
            if (_team2ScoreFraction >= 1f)
            {
                int whole = (int)_team2ScoreFraction;
                ScoreTeam2 += whole;
                _team2ScoreFraction -= whole;
            }
        }

        public void AddKillScore(int team)
        {
            if (team == 1) { ScoreTeam1 += KillScore; Team1Kills++; }
            else if (team == 2) { ScoreTeam2 += KillScore; Team2Kills++; }
        }

        public CaptureZone FindZoneAt(Vec2 position)
        {
            for (int i = 0; i < Zones.Count; i++)
            {
                if (Vec2.Distance(Zones[i].Center, position) <= Zones[i].Radius) return Zones[i];
            }
            return null;
        }
    }
}
