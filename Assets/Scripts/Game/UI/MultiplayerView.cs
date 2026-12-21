using System.Collections.Generic;
using System.Text;
using Offgrid.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Offgrid.Game
{
    /// <summary>
    /// Local multiplayer interface: host / join / discover / manual IP, lobby, team selection, ready state and
    /// the shared AR battlefield alignment step. All match state is host-authoritative in MultiplayerSession.
    /// </summary>
    public sealed class MultiplayerView : UiView
    {
        private Text _coinsText;

        // Browser / host config
        private RectTransform _browserPanel;
        private Text _browserStatus;
        private Button _findBtn, _reconnectBtn, _hostBtn;
        private InputField _roomNameInput, _joinInput;
        private RectTransform _roomsContainer;
        private string _roomsSig = "";
        private Text _hostNote;
        private readonly Button[] _modeBtns = new Button[6];
        private Button _diffBtn;
        private readonly Button[] _sizeBtns = new Button[3];
        private Text _modeDesc, _customSizeText;
        private GameMode _hostMode = GameMode.TeamDeathmatch;
        private int _hostDiff;
        private int _hostSize;

        // Connecting overlay
        private RectTransform _connectingPanel;
        private Text _connectingText;

        // Lobby
        private RectTransform _lobbyPanel;
        private Text _roomNameLabel, _roomInfoText, _lobbyStatus, _playersHead, _waitHostText;
        private RectTransform _playersContainer;
        private string _playersSig = "";
        private Button _readyBtn, _teamBtn, _alignBtn, _startBtn, _leaveBtn;

        // Alignment overlay
        private RectTransform _alignPanel;
        private Text _alignStatus, _alignQualityText;
        private Button _alignMarkerBtn, _alignFallbackBtn, _alignCloseBtn;
        private bool _alignOpen;
        private bool _markerFound;
        private Pose _markerPose;
        private float _markerQuality;
        private int _alignHash = -1;

        private float _poll;
        private MpState _lastState = MpState.Offline;
        private string _lastStatus = "";

        private static readonly GameMode[] HostModes =
        {
            GameMode.TeamDeathmatch, GameMode.FreeForAll, GameMode.CaptureTheZone, GameMode.CoopZombieSurvival, GameMode.CoopZombieHorde, GameMode.CoopMission
        };
        private static readonly string[] HostModeShort = { "TEAM DEATHMATCH", "FREE FOR ALL", "CAPTURE THE ZONE", "ZOMBIE SURVIVAL", "ZOMBIE HORDE", "COOP MISSION" };
        private static readonly string[] SizeNames = { "5 x 5 m", "8 x 8 m", "CUSTOM" };

        private MultiplayerSession Mp { get { return App != null ? App.Mp : null; } }

        // ============================================================================================ build

        public void Build(GameApp app, UIRoot ui, Transform layer)
        {
            App = app;
            UI = ui;
            Root = ViewKit.CreateRoot(layer, "Multiplayer");
            RectTransform root = Root;
            ViewKit.TopBar(root, "MULTIPLAYER", "Local wireless play: 1 host + up to 7 clients (Zombie Horde: up to 4 players). No internet or account needed.", ui, BackPressed, out _coinsText);

            BuildBrowser(root);
            BuildLobby(root);

            // Connecting overlay (shared)
            _connectingPanel = UIKit.Node(root, "Connecting");
            UIKit.Stretch(_connectingPanel, 0f, 0f, 0f, 0f);
            Image cdim = UIKit.Box(_connectingPanel, "Dim", ProceduralTextures.RoundedRect(48, 4, Color.white, Color.white, 0), new Color(0f, 0f, 0f, 0.8f), true);
            UIKit.Stretch(ViewKit.RectOf(cdim), 0f, 0f, 0f, 0f);
            Image cbox = UIKit.Panel(_connectingPanel, "Box", new Color(0.07f, 0.095f, 0.14f, 0.99f), 22, UIKit.Blue, 2);
            UIKit.Center(ViewKit.RectOf(cbox), 0f, 0f, 900f, 360f);
            Text ct = UIKit.Label(cbox.transform, "Title", "CONNECTING", 50, UIKit.Blue, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.TopCenter(ViewKit.RectOf(ct), 0f, 36f, 820f, 60f);
            _connectingText = UIKit.Label(cbox.transform, "Text", "", 28, UIKit.Ink, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            UIKit.Center(ViewKit.RectOf(_connectingText), 0f, 0f, 800f, 110f);
            Button cancel = UIKit.Button(cbox.transform, "Cancel", "CANCEL", UIKit.Panel2, UIKit.Ink, delegate
            {
                if (Mp != null) Mp.Leave();
                Refresh();
            }, 30, UIKit.Line);
            UIKit.BottomCenter(ViewKit.RectOf(cancel), 0f, 30f, 420f, 78f);
            _connectingPanel.gameObject.SetActive(false);
        }

        private void BuildBrowser(RectTransform root)
        {
            _browserPanel = UIKit.Node(root, "Browser");
            UIKit.TopLeft(_browserPanel, 0f, 140f, 1920f, 900f);

            // ---------------- Host config (left)
            Image left = UIKit.Panel(_browserPanel, "HostPanel", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.TopLeft(ViewKit.RectOf(left), 40f, 0f, 880f, 890f);
            Text lh = UIKit.Label(left.transform, "Head", "HOST A ROOM", 36, UIKit.Orange, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(lh), 28f, 18f, 500f, 46f);
            Text ld = UIKit.Label(left.transform, "Desc", "One player hosts the match. Others join with the room code or host IP address shown in the lobby. Works on a phone hotspot or a local Wi-Fi router without internet.", 22, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(ld), 28f, 66f, 824f, 62f);

            Text rn = UIKit.Label(left.transform, "RoomNameLabel", "ROOM NAME", 22, UIKit.Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(rn), 28f, 136f, 400f, 28f);
            _roomNameInput = UIKit.Input(left.transform, "RoomName", "OFFGRID ROOM", "", 26, 20);
            UIKit.TopLeft(ViewKit.RectOf(_roomNameInput), 28f, 168f, 824f, 64f);

            Text ml = UIKit.Label(left.transform, "ModeLabel", "GAME MODE", 22, UIKit.Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(ml), 28f, 244f, 400f, 28f);
            for (int i = 0; i < HostModes.Length; i++)
            {
                int idx = i;
                float bx = 28f + (i % 3) * 279f;
                float bw = 266f;
                float by = i < 3 ? 278f : 350f;
                Button b = UIKit.Button(left.transform, "Mode" + i, HostModeShort[i], UIKit.Panel2, UIKit.Dim, delegate
                {
                    _hostMode = HostModes[idx];
                    if (Mp != null && Mp.State == MpState.Browsing) { /* keep browsing */ }
                    App.PlayUiSound(SoundId.UiClick, 0.5f);
                    Refresh();
                }, 23, UIKit.Line);
                UIKit.TopLeft(ViewKit.RectOf(b), bx, by, bw, 64f);
                _modeBtns[i] = b;
            }
            _modeDesc = UIKit.Label(left.transform, "ModeDesc", "", 22, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(_modeDesc), 28f, 422f, 824f, 58f);

            Text dl = UIKit.Label(left.transform, "DiffLabel", "DIFFICULTY", 22, UIKit.Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(dl), 28f, 488f, 240f, 28f);
            _diffBtn = UIKit.Button(left.transform, "Diff", "", UIKit.Panel2, UIKit.Ink, delegate
            {
                _hostDiff = (_hostDiff + 1) % 3;
                App.PlayUiSound(SoundId.UiClick, 0.5f);
                Refresh();
            }, 24, UIKit.Line);
            UIKit.TopLeft(ViewKit.RectOf(_diffBtn), 28f, 520f, 250f, 64f);
            Text sl = UIKit.Label(left.transform, "SizeLabel", "FIELD SIZE", 22, UIKit.Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(sl), 300f, 488f, 400f, 28f);
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Button b = UIKit.Button(left.transform, "Size" + i, SizeNames[i], UIKit.Panel2, UIKit.Dim, delegate
                {
                    _hostSize = idx;
                    App.PlayUiSound(SoundId.UiClick, 0.5f);
                    Refresh();
                }, 23, UIKit.Line);
                UIKit.TopLeft(ViewKit.RectOf(b), 300f + i * 186f, 520f, 178f, 64f);
                _sizeBtns[i] = b;
            }
            _customSizeText = UIKit.Label(left.transform, "CustomSize", "", 21, UIKit.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(_customSizeText), 28f, 592f, 824f, 40f);

            Text lhint = UIKit.Label(left.transform, "Hint", "1 host + up to 7 clients. Team modes: 4 v 4. Free For All, Zombie Survival and Coop Mission: up to 8 players. Zombie Horde: up to 4 players.\nPorts: game 7777 (UDP), discovery 47777 (UDP).", 21, UIKit.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(lhint), 28f, 648f, 824f, 84f);

            _hostBtn = UIKit.Button(left.transform, "Host", "HOST A ROOM", UIKit.Orange, Color.white, HostPressed, 38, new Color(1f, 0.75f, 0.4f, 1f));
            UIKit.BottomLeft(ViewKit.RectOf(_hostBtn), 28f, 24f, 824f, 94f);

            // ---------------- Join (right)
            Image right = UIKit.Panel(_browserPanel, "JoinPanel", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.TopLeft(ViewKit.RectOf(right), 960f, 0f, 920f, 890f);
            Text rh = UIKit.Label(right.transform, "Head", "JOIN A ROOM", 36, UIKit.Blue, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(rh), 28f, 18f, 500f, 46f);

            _findBtn = UIKit.Button(right.transform, "Find", "FIND ROOMS", UIKit.Blue, Color.white, FindPressed, 28);
            UIKit.TopLeft(ViewKit.RectOf(_findBtn), 28f, 72f, 380f, 74f);
            _browserStatus = UIKit.Label(right.transform, "Status", "", 22, UIKit.Dim, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(_browserStatus), 424f, 72f, 468f, 74f);

            Text nr = UIKit.Label(right.transform, "NearbyLabel", "NEARBY ROOMS", 22, UIKit.Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(nr), 28f, 162f, 400f, 28f);
            _roomsContainer = UIKit.Node(right.transform, "Rooms");
            UIKit.TopLeft(_roomsContainer, 28f, 194f, 864f, 360f);

            Text jl = UIKit.Label(right.transform, "JoinLabel", "JOIN BY IP ADDRESS OR ROOM CODE", 22, UIKit.Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(jl), 28f, 572f, 600f, 28f);
            _joinInput = UIKit.Input(right.transform, "JoinInput", "192.168.43.1 or room code", "", 26, 40);
            UIKit.TopLeft(ViewKit.RectOf(_joinInput), 28f, 604f, 616f, 68f);
            Button joinBtn = UIKit.Button(right.transform, "JoinBtn", "JOIN", UIKit.Blue, Color.white, delegate
            {
                JoinAddress(_joinInput != null ? _joinInput.text : "", false);
            }, 30);
            UIKit.TopLeft(ViewKit.RectOf(joinBtn), 660f, 604f, 232f, 68f);

            _reconnectBtn = UIKit.Button(right.transform, "Reconnect", "RECONNECT", UIKit.Panel2, UIKit.Ink, delegate
            {
                if (Mp == null) return;
                if (string.IsNullOrEmpty(Mp.LastJoinAddress)) { App.PlayUiSound(SoundId.Error, 0.5f); UI.Toast("No previous connection to reconnect to."); return; }
                JoinAddress(Mp.LastJoinAddress, true);
            }, 26, UIKit.Line);
            UIKit.TopLeft(ViewKit.RectOf(_reconnectBtn), 28f, 690f, 340f, 68f);
            Text jh = UIKit.Label(right.transform, "JoinHint", "Manual join ignores discovery. Type the address shown in the host lobby, for example 192.168.43.1", 20, UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(jh), 386f, 690f, 506f, 68f);

            _hostNote = UIKit.Label(right.transform, "Note", "Discovery uses UDP broadcast on port 47777. Some hotspots block broadcasts or device-to-device traffic. If a room is not listed, use JOIN BY IP ADDRESS or RECONNECT. All phones must be on the same hotspot or Wi-Fi router.", 21, UIKit.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(_hostNote), 28f, 776f, 864f, 92f);
        }

        private void BuildLobby(RectTransform root)
        {
            _lobbyPanel = UIKit.Node(root, "Lobby");
            UIKit.TopLeft(_lobbyPanel, 0f, 140f, 1920f, 900f);

            // Left: room info and local actions
            Image left = UIKit.Panel(_lobbyPanel, "InfoPanel", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.TopLeft(ViewKit.RectOf(left), 40f, 0f, 780f, 890f);
            Text lh = UIKit.Label(left.transform, "Head", "ROOM", 26, UIKit.Orange, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(lh), 28f, 20f, 400f, 32f);
            _roomNameLabel = UIKit.Label(left.transform, "RoomName", "", 38, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(_roomNameLabel), 28f, 56f, 724f, 50f);
            _roomInfoText = UIKit.Label(left.transform, "RoomInfo", "", 24, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(_roomInfoText), 28f, 116f, 724f, 320f);

            _readyBtn = UIKit.Button(left.transform, "Ready", "READY", UIKit.Panel2, UIKit.Ink, delegate
            {
                if (Mp == null) return;
                LobbyPlayerInfo me = Mp.LocalLobbyInfo;
                bool next = me == null || !me.Ready;
                Mp.RequestSetReady(next);
                App.PlayUiSound(SoundId.UiClick, 0.6f);
                Refresh();
            }, 30, UIKit.Line);
            UIKit.TopLeft(ViewKit.RectOf(_readyBtn), 28f, 452f, 724f, 86f);

            _teamBtn = UIKit.Button(left.transform, "Team", "SWITCH TEAM", UIKit.Panel2, UIKit.Ink, delegate
            {
                if (Mp == null) return;
                LobbyPlayerInfo me = Mp.LocalLobbyInfo;
                int cur = me != null ? me.Team : 0;
                Mp.RequestSetTeam(cur == 0 ? 1 : 0);
                App.PlayUiSound(SoundId.UiClick, 0.6f);
                Refresh();
            }, 28, UIKit.Line);
            UIKit.TopLeft(ViewKit.RectOf(_teamBtn), 28f, 552f, 724f, 76f);

            _alignBtn = UIKit.Button(left.transform, "Align", "ALIGN BATTLEFIELD", UIKit.Orange, Color.white, OpenAlign, 30, new Color(1f, 0.75f, 0.4f, 1f));
            UIKit.TopLeft(ViewKit.RectOf(_alignBtn), 28f, 640f, 724f, 80f);

            _leaveBtn = UIKit.Button(left.transform, "Leave", "LEAVE ROOM", UIKit.Panel2, UIKit.Ink, delegate
            {
                if (Mp != null) Mp.Leave();
                _alignOpen = false;
                if (_alignPanel != null) _alignPanel.gameObject.SetActive(false);
                App.PlayUiSound(SoundId.UiBack, 0.6f);
                Refresh();
            }, 28, UIKit.Line);
            UIKit.TopLeft(ViewKit.RectOf(_leaveBtn), 28f, 734f, 724f, 72f);
            Text note = UIKit.Label(left.transform, "Note", "Tip: every player scans the same marker (or places the field in front of themselves) so all devices share one battlefield coordinate system.", 20, UIKit.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.BottomLeft(ViewKit.RectOf(note), 28f, 20f, 724f, 56f);

            // Right: players and match control
            Image right = UIKit.Panel(_lobbyPanel, "PlayersPanel", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.TopLeft(ViewKit.RectOf(right), 860f, 0f, 1020f, 890f);
            _playersHead = UIKit.Label(right.transform, "PlayersHead", "PLAYERS", 34, UIKit.Blue, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(_playersHead), 28f, 20f, 600f, 44f);
            _lobbyStatus = UIKit.Label(right.transform, "Status", "", 24, UIKit.Orange, TextAnchor.MiddleLeft, FontStyle.Bold, true);
            UIKit.TopLeft(ViewKit.RectOf(_lobbyStatus), 28f, 68f, 964f, 44f);
            _playersContainer = UIKit.Node(right.transform, "Players");
            UIKit.TopLeft(_playersContainer, 28f, 120f, 964f, 620f);

            _startBtn = UIKit.Button(right.transform, "Start", "START MATCH", UIKit.Green, new Color(0.03f, 0.1f, 0.07f, 1f), delegate
            {
                if (Mp == null) return;
                App.PlayUiSound(SoundId.UiConfirm, 0.7f);
                Mp.RequestStartMatch();
                Refresh();
            }, 36);
            UIKit.TopLeft(ViewKit.RectOf(_startBtn), 28f, 772f, 460f, 92f);
            _waitHostText = UIKit.Label(right.transform, "WaitHost", "Waiting for the host to start the match. Get READY and ALIGN the battlefield first.", 24, UIKit.Dim, TextAnchor.MiddleLeft, FontStyle.Bold, true);
            UIKit.TopLeft(ViewKit.RectOf(_waitHostText), 28f, 780f, 460f, 76f);
            Text shint = UIKit.Label(right.transform, "StartHint", "All players must be READY and ALIGNED. Team modes need at least one player on each team.", 20, UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(shint), 512f, 780f, 480f, 76f);

            BuildAlignOverlay();
            _lobbyPanel.gameObject.SetActive(false);
        }

        private void BuildAlignOverlay()
        {
            _alignPanel = UIKit.Node(_lobbyPanel, "AlignOverlay");
            UIKit.Stretch(_alignPanel, 0f, 0f, 0f, 0f);
            Image dim = UIKit.Box(_alignPanel, "Dim", ProceduralTextures.RoundedRect(48, 4, Color.white, Color.white, 0), new Color(0f, 0f, 0f, 0.82f), true);
            UIKit.Stretch(ViewKit.RectOf(dim), 0f, 0f, 0f, 0f);
            Image box = UIKit.Panel(_alignPanel, "Box", new Color(0.07f, 0.095f, 0.14f, 0.99f), 24, UIKit.Gold, 3);
            UIKit.Center(ViewKit.RectOf(box), 0f, 0f, 1220f, 780f);
            Text title = UIKit.Label(box.transform, "Title", "ALIGN THE BATTLEFIELD", 50, UIKit.Gold, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.TopCenter(ViewKit.RectOf(title), 0f, 30f, 1100f, 60f);
            Text steps = UIKit.Label(box.transform, "Steps",
                "1. Print the OFFGRID AR marker (printed size 20 x 20 cm) or show it on another screen.\n2. Put the marker flat on the floor near the middle of the play area.\n3. Stand 1-2 m from the marker and point the camera at it. Hold the phone steady.\n4. When the marker is detected, press ALIGN WITH MARKER.\n5. No marker, or played in simulated mode? Press PLACE IN FRONT OF ME to put the shared field on the floor ahead of you.",
                24, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(steps), 56f, 104f, 1108f, 150f);

            _alignStatus = UIKit.Label(box.transform, "Status", "", 32, UIKit.Blue, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            UIKit.TopLeft(ViewKit.RectOf(_alignStatus), 56f, 270f, 1108f, 110f);
            _alignQualityText = UIKit.Label(box.transform, "Quality", "", 24, UIKit.Dim, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            UIKit.TopCenter(ViewKit.RectOf(_alignQualityText), 0f, 384f, 1108f, 40f);

            _alignMarkerBtn = UIKit.Button(box.transform, "Marker", "ALIGN WITH MARKER", UIKit.Blue, Color.white, ConfirmMarker, 30);
            UIKit.TopLeft(ViewKit.RectOf(_alignMarkerBtn), 56f, 452f, 530f, 90f);
            _alignFallbackBtn = UIKit.Button(box.transform, "Fallback", "PLACE IN FRONT OF ME", UIKit.Panel3, UIKit.Ink, ConfirmFallback, 28, UIKit.Line);
            UIKit.TopLeft(ViewKit.RectOf(_alignFallbackBtn), 634f, 452f, 530f, 90f);

            _alignCloseBtn = UIKit.Button(box.transform, "Close", "BACK TO LOBBY", UIKit.Panel2, UIKit.Ink, CloseAlign, 28, UIKit.Line);
            UIKit.TopCenter(ViewKit.RectOf(_alignCloseBtn), 0f, 574f, 460f, 80f);
            Text note = UIKit.Label(box.transform, "Note", "Alignment is visual. Make sure the field outline lies on the floor around the whole group, with at least 1 m of clear space outside the boundary. Do not walk while looking at the phone.", 21, UIKit.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            UIKit.BottomCenter(ViewKit.RectOf(note), 0f, 28f, 1100f, 64f);
            _alignPanel.gameObject.SetActive(false);
        }

        // ============================================================================================ actions

        private void BackPressed()
        {
            if (Mp == null) { App.ReturnToMenu(); return; }
            if (Mp.State == MpState.InLobby || Mp.State == MpState.PostMatch)
            {
                App.PlayUiSound(SoundId.Error, 0.5f);
                UI.Toast("Leave the room first.");
                return;
            }
            App.PlayUiSound(SoundId.UiBack, 0.6f);
            App.ReturnToMenu();
        }

        private void HostPressed()
        {
            if (Mp == null) return;
            string roomName = _roomNameInput != null ? (_roomNameInput.text ?? "").Trim() : "";
            if (roomName.Length == 0) roomName = (App.Save.Profile.Username ?? "Operator") + "'s room";
            if (roomName.Length > 20) roomName = roomName.Substring(0, 20);
            float w, d;
            GetHostFieldSize(out w, out d);
            string error;
            bool ok = Mp.HostRoom(roomName, _hostMode, _hostDiff, w, d, out error);
            if (!ok)
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast(string.IsNullOrEmpty(error) ? "Could not host the room." : error);
                return;
            }
            App.PlayUiSound(SoundId.UiConfirm, 0.8f);
            _lastState = Mp.State;
            Refresh();
        }

        private void GetHostFieldSize(out float w, out float d)
        {
            if (_hostSize == 0) { w = Battlefield.DefaultSmallMpSize; d = Battlefield.DefaultSmallMpSize; }
            else if (_hostSize == 1) { w = Battlefield.DefaultLargeMpSize; d = Battlefield.DefaultLargeMpSize; }
            else
            {
                w = Mathf.Clamp(App.Save.Settings.CustomBoundaryWidth, Battlefield.MinSize, Battlefield.MaxSize);
                d = Mathf.Clamp(App.Save.Settings.CustomBoundaryDepth, Battlefield.MinSize, Battlefield.MaxSize);
            }
        }

        private void FindPressed()
        {
            if (Mp == null) return;
            App.PlayUiSound(SoundId.UiClick, 0.6f);
            if (Mp.State == MpState.Browsing) Mp.StopDiscovery();
            else
            {
                _roomsSig = "";
                Mp.StartBrowsing();
            }
            Refresh();
        }

        private void JoinAddress(string raw, bool reconnect)
        {
            if (Mp == null) return;
            string text = (raw ?? "").Trim();
            if (text.Length == 0)
            {
                App.PlayUiSound(SoundId.Error, 0.5f);
                UI.Toast("Enter the host IP address or room code.");
                return;
            }
            string error;
            bool started;
            DiscoveredRoom known = Mp.FindRoomByCode(text.ToUpperInvariant());
            if (known != null && !reconnect)
            {
                started = Mp.JoinRoom(known.HostAddress, (ushort)known.Port, out error);
            }
            else
            {
                started = Mp.JoinRoom(text, (ushort)MultiplayerSession.DefaultPort, out error);
            }
            if (!started)
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast(string.IsNullOrEmpty(error) ? "Could not start the connection." : error);
                Refresh();
                return;
            }
            App.PlayUiSound(SoundId.UiClick, 0.6f);
            _lastState = Mp.State;
            Refresh();
        }

        private void OpenAlign()
        {
            if (Mp == null) return;
            _alignOpen = true;
            _markerFound = false;
            _markerQuality = 0f;
            _alignHash = -1;
            _alignPanel.gameObject.SetActive(true);
            App.PlayUiSound(SoundId.UiClick, 0.5f);
            UpdateMarkerScan();
        }

        private void CloseAlign()
        {
            _alignOpen = false;
            _alignPanel.gameObject.SetActive(false);
            App.PlayUiSound(SoundId.UiBack, 0.5f);
            Refresh();
        }

        private void ConfirmMarker()
        {
            if (Mp == null || !_markerFound || App.Field == null) return;
            if (Mp.LocalAligned) { CloseAlign(); return; }
            float w, d;
            GetLobbyFieldSize(out w, out d);
            float yaw = _markerPose.rotation.eulerAngles.y;
            Vector3 center = _markerPose.position;
            center.y = 0f;
            App.Field.Place(center, yaw, w, d);
            App.OnLobbyAlignmentPlaced();
            if (App.Save.Settings.HapticsEnabled) Handheld.Vibrate();
            App.PlayUiSound(SoundId.UiConfirm, 0.8f);
            CloseAlign();
            UI.Toast("Battlefield aligned with the marker. Quality " + Mathf.RoundToInt(_markerQuality * 100f) + "%. Press READY when you are set.");
        }

        private void ConfirmFallback()
        {
            if (Mp == null || App.Field == null || App.Rig == null) return;
            if (Mp.LocalAligned) { CloseAlign(); return; }
            float w, d;
            GetLobbyFieldSize(out w, out d);
            Vector3 center = App.Rig.GroundPosition + App.Rig.FlatForward * (d * 0.5f - 0.55f);
            center.y = 0f;
            App.Field.Place(center, App.Rig.Yaw, w, d);
            App.OnLobbyAlignmentPlaced();
            if (App.Save.Settings.HapticsEnabled) Handheld.Vibrate();
            App.PlayUiSound(SoundId.UiConfirm, 0.8f);
            CloseAlign();
            UI.Toast("Battlefield placed on the floor in front of you. Press READY when you are set.");
        }

        private void GetLobbyFieldSize(out float w, out float d)
        {
            LobbySnapshot snap = Mp.Snapshot;
            w = snap != null ? Mathf.Clamp(snap.FieldWidth, Battlefield.MinSize, Battlefield.MaxSize) : Battlefield.DefaultSmallMpSize;
            d = snap != null ? Mathf.Clamp(snap.FieldDepth, Battlefield.MinSize, Battlefield.MaxSize) : Battlefield.DefaultSmallMpSize;
        }

        // ============================================================================================ refresh

        public override void Show()
        {
            _lastState = Mp != null ? Mp.State : MpState.Offline;
            _lastStatus = Mp != null ? (Mp.StatusMessage ?? "") : "";
            _roomsSig = "";
            _playersSig = "";
            _alignOpen = false;
            if (_alignPanel != null) _alignPanel.gameObject.SetActive(false);
            base.Show();
        }

        public override void Refresh()
        {
            if (App == null || Mp == null) return;
            ViewKit.RefreshCoins(_coinsText, App);
            MpState st = Mp.State;
            bool lobby = st == MpState.InLobby || st == MpState.PostMatch || st == MpState.InMatch;
            if (_browserPanel != null) _browserPanel.gameObject.SetActive(!lobby && st != MpState.Connecting);
            if (_connectingPanel != null) _connectingPanel.gameObject.SetActive(st == MpState.Connecting);
            if (_lobbyPanel != null) _lobbyPanel.gameObject.SetActive(lobby);
            if (st == MpState.Connecting)
            {
                if (_connectingText != null) _connectingText.text = (string.IsNullOrEmpty(Mp.StatusMessage) ? "Opening a connection to the host..." : Mp.StatusMessage) + (string.IsNullOrEmpty(Mp.LastJoinAddress) ? "" : "\n" + Mp.LastJoinAddress);
                return;
            }
            if (lobby) RefreshLobby();
            else RefreshBrowser();
        }

        private void RefreshBrowser()
        {
            MultiplayerSession mp = Mp;
            bool browsing = mp.State == MpState.Browsing;
            if (_findBtn != null)
            {
                if (mp.DiscoveryUnsupported) UIKit.SetButton(_findBtn, "DISCOVERY UNAVAILABLE", false, UIKit.Panel3);
                else if (browsing) UIKit.SetButton(_findBtn, "STOP SEARCH", true, UIKit.Panel3);
                else UIKit.SetButton(_findBtn, "FIND ROOMS", true, UIKit.Blue);
            }

            string status;
            Color statusColor = UIKit.Dim;
            if (browsing) { status = "Searching for rooms on the local network..."; statusColor = UIKit.Blue; }
            else if (mp.State == MpState.Failed) { status = "Connection failed: " + (mp.LastError ?? "unknown error"); statusColor = UIKit.Red; }
            else if (!string.IsNullOrEmpty(mp.LastError)) { status = "Last error: " + mp.LastError; statusColor = UIKit.Orange; }
            else status = "Idle. Find rooms or join by IP.";
            if (browsing && mp.Rooms != null && mp.Rooms.Count > 0) status = "Searching... " + mp.Rooms.Count + (mp.Rooms.Count == 1 ? " room found." : " rooms found.");
            if (_browserStatus != null) { _browserStatus.text = status; _browserStatus.color = statusColor; }

            if (_reconnectBtn != null)
            {
                bool hasLast = !string.IsNullOrEmpty(mp.LastJoinAddress);
                UIKit.SetButton(_reconnectBtn, hasLast ? "RECONNECT  (" + mp.LastJoinAddress + ")" : "RECONNECT", hasLast, UIKit.Panel2);
            }

            // Host mode buttons
            for (int i = 0; i < HostModes.Length; i++)
            {
                bool active = HostModes[i] == _hostMode;
                StyleTab(_modeBtns[i], active);
            }
            if (_diffBtn != null) UIKit.SetButton(_diffBtn, CombatMath.DifficultyName(_hostDiff).ToUpperInvariant(), true, UIKit.Panel2);
            for (int i = 0; i < 3; i++) StyleTab(_sizeBtns[i], i == _hostSize);
            float w, d;
            GetHostFieldSize(out w, out d);
            if (_modeDesc != null)
            {
                switch (_hostMode)
                {
                    case GameMode.TeamDeathmatch: _modeDesc.text = "TEAM DEATHMATCH: 4 versus 4. First team to " + MultiplayerSession.TdmKillTarget + " eliminations wins. Needs at least one player on each team."; break;
                    case GameMode.FreeForAll: _modeDesc.text = "FREE FOR ALL: every player for themselves, up to 8 players. First to " + MultiplayerSession.FfaKillTarget + " eliminations wins."; break;
                    case GameMode.CaptureTheZone: _modeDesc.text = "CAPTURE THE ZONE: two teams hold one zone in the middle of the field to earn points. First team to " + MultiplayerSession.ZonePointTarget + " points wins."; break;
                    case GameMode.CoopZombieSurvival: _modeDesc.text = "ZOMBIE SURVIVAL: up to 8 players fight together against waves of AI drones. Survive " + MultiplayerSession.CoopSurvivalWaves + " waves."; break;
                    case GameMode.CoopZombieHorde: _modeDesc.text = "ZOMBIE HORDE: 4 players vs endless zombie levels. Each level adds more and stronger zombies. Downed players return after each level."; break;
                    default: _modeDesc.text = "COOP MISSION: up to 8 players work together to reach a team score of " + MultiplayerSession.CoopMissionScoreTarget + " before time runs out."; break;
                }
            }
            if (_customSizeText != null)
            {
                if (_hostSize == 2) _customSizeText.text = "Custom field: " + w.ToString("0.0") + " x " + d.ToString("0.0") + " m (from Settings > Battlefield). Use only what your room can track safely.";
                else _customSizeText.text = "Field: " + w.ToString("0.0") + " x " + d.ToString("0.0") + " m. Keep players and spectators out of the play area.";
                _customSizeText.color = _hostSize == 2 ? UIKit.Orange : UIKit.Muted;
            }
            if (_hostNote != null)
            {
                _hostNote.text = mp.DiscoveryUnsupported
                    ? "Automatic room discovery is not available on this device. Create a hotspot or Wi-Fi network, host a room, and type the host IP address shown in the host lobby into JOIN BY IP ADDRESS."
                    : "Discovery uses UDP broadcast on port 47777. Some hotspots block broadcasts or device-to-device traffic. If a room is not listed, use JOIN BY IP ADDRESS or RECONNECT. All phones must be on the same hotspot or Wi-Fi router.";
                _hostNote.color = mp.DiscoveryUnsupported ? UIKit.Orange : UIKit.Muted;
            }

            RefreshRooms();
        }

        private void RefreshRooms()
        {
            if (_roomsContainer == null) return;
            List<DiscoveredRoom> rooms = Mp.Rooms;
            var sb = new StringBuilder();
            int shown = 0;
            if (rooms != null)
            {
                for (int i = 0; i < rooms.Count && shown < 4; i++)
                {
                    DiscoveredRoom r = rooms[i];
                    if (r == null) continue;
                    sb.Append(r.RoomCode).Append('|').Append(r.HostAddress).Append('|').Append(r.Port).Append('|').Append(r.RoomName).Append('|').Append(r.Players).Append('|').Append(r.Mode).Append(';');
                    shown++;
                }
            }
            sb.Append("state=").Append((int)Mp.State);
            string sig = sb.ToString();
            if (sig == _roomsSig) return;
            _roomsSig = sig;
            UIKit.Clear(_roomsContainer);

            int count = 0;
            if (rooms != null)
            {
                for (int i = 0; i < rooms.Count && count < 4; i++)
                {
                    DiscoveredRoom r = rooms[i];
                    if (r == null) continue;
                    float y = count * 90f;
                    Image row = UIKit.Panel(_roomsContainer, "Room" + count, UIKit.Panel2, 14, UIKit.Line, 2);
                    UIKit.TopLeft(ViewKit.RectOf(row), 0f, y, 864f, 82f);
                    Text name = UIKit.Label(row.transform, "Name", string.IsNullOrEmpty(r.RoomName) ? "Room" : r.RoomName, 26, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
                    UIKit.TopLeft(ViewKit.RectOf(name), 18f, 8f, 420f, 34f);
                    GameMode rm = (GameMode)r.Mode;
                    string meta = UIKit.ModeName(rm) + "  |  players " + r.Players + " / " + r.MaxPlayers + "  |  code " + r.RoomCode + "  |  " + r.HostAddress + ":" + r.Port;
                    Text metaText = UIKit.Label(row.transform, "Meta", meta, 20, UIKit.Dim, TextAnchor.LowerLeft);
                    UIKit.BottomLeft(ViewKit.RectOf(metaText), 18f, 8f, 680f, 30f);
                    string addr = r.HostAddress;
                    int port = r.Port;
                    Button join = UIKit.Button(row.transform, "Join", "JOIN", UIKit.Blue, Color.white, delegate { JoinAddress(addr + ":" + port, true); }, 26);
                    UIKit.RightCenter(ViewKit.RectOf(join), 120f, 0f, 150f, 60f);
                    count++;
                }
            }
            if (count == 0)
            {
                string msg = Mp.State == MpState.Browsing
                    ? "Searching... No rooms found yet.\nThe host must press HOST A ROOM. Both phones must be on the same hotspot or Wi-Fi network."
                    : "No rooms listed.\nPress FIND ROOMS, or join with the host IP address shown in the host lobby.";
                Text empty = UIKit.Label(_roomsContainer, "Empty", msg, 24, UIKit.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, true);
                UIKit.TopLeft(ViewKit.RectOf(empty), 0f, 70f, 864f, 130f);
            }
        }

        private static void StyleTab(Button b, bool active)
        {
            if (b == null) return;
            UiButtonRef reff = UIKit.Ref(b);
            if (reff == null) return;
            reff.FillColor = active ? UIKit.Blue : UIKit.Panel2;
            reff.Background.sprite = active ? UIKit.BoxSpriteBordered(UIKit.Blue, UIKit.Blue, 14, 2) : UIKit.BoxSpriteBordered(UIKit.Panel2, UIKit.Line, 14, 2);
            reff.Label.color = active ? Color.white : UIKit.Dim;
        }

        private void RefreshLobby()
        {
            MultiplayerSession mp = Mp;
            LobbySnapshot snap = mp.Snapshot;
            if (snap == null) return;
            bool host = mp.IsHost;

            if (_roomNameLabel != null) _roomNameLabel.text = string.IsNullOrEmpty(snap.RoomName) ? (string.IsNullOrEmpty(mp.RoomName) ? "ROOM" : mp.RoomName) : snap.RoomName;
            string code = string.IsNullOrEmpty(snap.RoomCode) ? mp.RoomCode : snap.RoomCode;

            float fw = Mathf.Clamp(snap.FieldWidth, Battlefield.MinSize, Battlefield.MaxSize);
            float fd = Mathf.Clamp(snap.FieldDepth, Battlefield.MinSize, Battlefield.MaxSize);
            var info = new StringBuilder();
            info.Append("ROOM CODE: ").Append(string.IsNullOrEmpty(code) ? "-" : code).Append('\n');
            if (host)
            {
                string addr = string.IsNullOrEmpty(mp.LocalAddressDisplay) ? "not connected to Wi-Fi" : mp.LocalAddressDisplay + ":" + MultiplayerSession.DefaultPort;
                info.Append("HOST ADDRESS: ").Append(addr).Append('\n');
                info.Append("Other players type this address in JOIN BY IP ADDRESS, or pick this room from the nearby list.\n");
            }
            else
            {
                info.Append("HOST: ").Append(string.IsNullOrEmpty(mp.LastJoinAddress) ? "local network" : mp.LastJoinAddress).Append('\n');
                info.Append("You joined this room as a client.\n");
            }
            info.Append("MODE: ").Append(UIKit.ModeName(snap.Mode)).Append('\n');
            info.Append("DIFFICULTY: ").Append(CombatMath.DifficultyName(snap.Difficulty)).Append('\n');
            info.Append("FIELD: ").Append(fw.ToString("0.0")).Append(" x ").Append(fd.ToString("0.0")).Append(" m\n");
            info.Append("YOU ARE: ").Append(host ? "HOST" : "CLIENT");
            if (_roomInfoText != null) _roomInfoText.text = info.ToString();

            LobbyPlayerInfo me = mp.LocalLobbyInfo;
            bool ready = me != null && me.Ready;
            bool aligned = mp.LocalAligned;
            if (_readyBtn != null) UIKit.SetButton(_readyBtn, ready ? "READY: YES  (tap to cancel)" : "READY: NO  (tap when you are set)", true, ready ? UIKit.Blue : UIKit.Panel2);
            bool teamMode = MultiplayerSession.UsesTeams(snap.Mode);
            if (_teamBtn != null)
            {
                _teamBtn.gameObject.SetActive(teamMode);
                if (teamMode)
                {
                    string teamName = me != null && me.Team == 1 ? "BRAVO" : "ALPHA";
                    UIKit.SetButton(_teamBtn, "TEAM: " + teamName + "  (tap to switch)", true, UIKit.Panel2);
                }
            }
            if (_alignBtn != null)
            {
                UIKit.SetButton(_alignBtn, aligned ? "ALIGNED  -  ALIGN AGAIN" : "ALIGN BATTLEFIELD", true, aligned ? UIKit.Blue : UIKit.Orange);
            }

            int count = snap.Players != null ? snap.Players.Count : 0;
            if (_playersHead != null) _playersHead.text = "PLAYERS  " + count + " / " + MultiplayerSession.MaxPlayersForMode(snap.Mode);
            if (_lobbyStatus != null)
            {
                string status = mp.StatusMessage ?? "";
                _lobbyStatus.text = status;
                _lobbyStatus.color = UIKit.Orange;
            }

            if (_startBtn != null) _startBtn.gameObject.SetActive(host);
            if (_waitHostText != null) _waitHostText.gameObject.SetActive(!host);

            RefreshPlayers(snap, mp);
        }

        private void RefreshPlayers(LobbySnapshot snap, MultiplayerSession mp)
        {
            if (_playersContainer == null) return;
            var sb = new StringBuilder();
            sb.Append((int)snap.Mode).Append('|');
            if (snap.Players != null)
            {
                for (int i = 0; i < snap.Players.Count; i++)
                {
                    LobbyPlayerInfo p = snap.Players[i];
                    if (p == null) continue;
                    sb.Append(p.ClientId).Append(':').Append(p.Name).Append(':').Append(p.Team).Append(':').Append(p.Ready ? 1 : 0).Append(':').Append(p.AlignReady ? 1 : 0).Append(':').Append(Mathf.RoundToInt(p.AlignQuality * 100f)).Append(';');
                }
            }
            ulong self = 0;
            ulong myId = LocalIdGuess(mp, snap);
            sb.Append("self=").Append(myId);
            string sig = sb.ToString();
            if (sig == _playersSig) return;
            _playersSig = sig;
            UIKit.Clear(_playersContainer);

            if (snap.Players == null) return;
            bool teamMode = MultiplayerSession.UsesTeams(snap.Mode);
            for (int i = 0; i < snap.Players.Count && i < MultiplayerSession.MaxPlayersForMode(snap.Mode); i++)
            {
                LobbyPlayerInfo p = snap.Players[i];
                if (p == null) continue;
                bool isSelf = p.ClientId == myId;
                bool isHost = i == 0 || p.ClientId == 0UL;
                Color accent = !teamMode ? UIKit.Blue : (p.Team == 1 ? UIKit.Orange : UIKit.Blue);
                Image row = UIKit.Panel(_playersContainer, "P" + i, UIKit.Panel2, 14, isSelf ? UIKit.Gold : UIKit.Line, isSelf ? 3 : 2);
                UIKit.TopLeft(ViewKit.RectOf(row), 0f, i * 80f, 964f, 72f);
                RectTransform bar = UIKit.Node(row.transform, "Bar");
                UIKit.LeftCenter(bar, 10f, 0f, 8f, 50f);
                Image barImg = bar.gameObject.AddComponent<Image>();
                barImg.sprite = UIKit.BoxSprite(accent, 4);
                barImg.raycastTarget = false;
                string team = teamMode ? (p.Team == 1 ? "[BRAVO] " : "[ALPHA] ") : "";
                string title = (i + 1) + ".  " + team + (p.Name ?? "Operator") + (isSelf ? "  (YOU)" : "") + (isHost ? "  - HOST" : "") + (p.Connected ? "" : "  - RECONNECTING");
                Text nameText = UIKit.Label(row.transform, "Name", title, 25, UIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIKit.LeftCenter(ViewKit.RectOf(nameText), 30f, 0f, 490f, 36f);
                Text readyText = UIKit.Label(row.transform, "Ready", p.Ready ? "READY" : "NOT READY", 22, p.Ready ? UIKit.Green : UIKit.Muted, TextAnchor.MiddleRight, FontStyle.Bold);
                UIKit.RightCenter(ViewKit.RectOf(readyText), 300f, 0f, 150f, 32f);
                string alignText = p.AlignReady ? ("ALIGNED " + Mathf.RoundToInt(Mathf.Clamp01(p.AlignQuality) * 100f) + "%") : "NOT ALIGNED";
                Text alignLabel = UIKit.Label(row.transform, "Align", alignText, 22, p.AlignReady ? UIKit.Blue : UIKit.Orange, TextAnchor.MiddleRight, FontStyle.Bold);
                UIKit.RightCenter(ViewKit.RectOf(alignLabel), 18f, 0f, 270f, 32f);
            }
            self = myId;
        }

        /// <summary>The snapshot does not carry "self", so use the session's local info object identity by name fallback.</summary>
        private ulong LocalIdGuess(MultiplayerSession mp, LobbySnapshot snap)
        {
            LobbyPlayerInfo me = mp.LocalLobbyInfo;
            if (me != null) return me.ClientId;
            // Fallback: the local player is the host on a host device, otherwise the newest non-host entry.
            if (mp.IsHost) return 0UL;
            if (snap.Players != null && snap.Players.Count > 0)
            {
                for (int i = snap.Players.Count - 1; i >= 0; i--)
                {
                    if (snap.Players[i] != null && snap.Players[i].ClientId != 0UL) return snap.Players[i].ClientId;
                }
            }
            return 0UL;
        }

        // ============================================================================================ alignment scan

        private void UpdateMarkerScan()
        {
            if (Mp == null) return;
            bool aligned = Mp.LocalAligned;
            bool ar = App.AR != null && App.AR.Mode == ArMode.Ar;
            bool found = false;
            Pose pose = default(Pose);
            float quality = 0f;
            if (ar && !aligned && App.AR.TryGetMarkerPose(out pose, out quality))
            {
                found = true;
                _markerPose = pose;
                _markerQuality = Mathf.Clamp01(quality);
            }
            _markerFound = found;
            if (!found) _markerQuality = 0f;
            int hash = (aligned ? 1 : 0) | (ar ? 2 : 0) | (found ? 4 : 0) | (App.AR != null && App.AR.HasMarkerLibrary ? 8 : 0) | (Mathf.RoundToInt(_markerQuality * 20f) << 4) | (aligned && Mp.LocalAlignQuality > 0f ? 1 << 12 : 0);
            if (hash == _alignHash) return;
            _alignHash = hash;
            RefreshAlign();
        }

        private void RefreshAlign()
        {
            if (_alignStatus == null) return;
            bool aligned = Mp != null && Mp.LocalAligned;
            bool ar = App.AR != null && App.AR.Mode == ArMode.Ar;
            float quality = mpQuality();
            if (aligned)
            {
                _alignStatus.text = "ALIGNMENT CONFIRMED";
                _alignStatus.color = UIKit.Green;
                _alignQualityText.text = "Quality: " + Mathf.RoundToInt(quality * 100f) + "%.  Wait in the lobby until the host starts the match. You can align again if the field looks wrong.";
            }
            else if (ar && _markerFound)
            {
                _alignStatus.text = "MARKER DETECTED - HOLD STEADY";
                _alignStatus.color = UIKit.Green;
                _alignQualityText.text = "Marker quality: " + Mathf.RoundToInt(_markerQuality * 100f) + "%. Press ALIGN WITH MARKER to lock the battlefield to this marker.";
            }
            else if (ar)
            {
                _alignStatus.text = App.AR.HasMarkerLibrary ? "SCANNING FOR THE OFFGRID AR MARKER..." : "NO MARKER LIBRARY IN THIS BUILD";
                _alignStatus.color = UIKit.Blue;
                _alignQualityText.text = App.AR.HasMarkerLibrary
                    ? "Point the camera at the printed marker, about 1-2 m away, in good light. Move slowly until the marker is detected. You can also use PLACE IN FRONT OF ME."
                    : "Marker scanning is not configured on this device. Use PLACE IN FRONT OF ME to align on the floor ahead of you.";
            }
            else
            {
                _alignStatus.text = "SIMULATED MODE - NO CAMERA MARKER SCAN";
                _alignStatus.color = UIKit.Blue;
                _alignQualityText.text = "Marker scanning needs an AR phone. Use PLACE IN FRONT OF ME to put the shared field on the floor ahead of your viewpoint.";
            }

            if (_alignMarkerBtn != null)
            {
                _alignMarkerBtn.gameObject.SetActive(ar);
                UIKit.SetButton(_alignMarkerBtn, "ALIGN WITH MARKER", _markerFound && !aligned, UIKit.Blue);
            }
            if (_alignFallbackBtn != null)
            {
                UIKit.SetButton(_alignFallbackBtn, "PLACE IN FRONT OF ME", !aligned, UIKit.Panel3);
            }
        }

        private float mpQuality()
        {
            if (Mp == null) return 0f;
            LobbyPlayerInfo me = Mp.LocalLobbyInfo;
            if (me != null && me.AlignQuality > 0f) return Mathf.Clamp01(me.AlignQuality);
            return Mp.LocalAlignQuality;
        }

        // ============================================================================================ tick

        public override void Tick(float dt)
        {
            if (App == null || Mp == null || UI == null || UI.PauseOpen) return;
            _poll += dt;
            if (_poll < 0.25f) return;
            _poll = 0f;
            MultiplayerSession mp = Mp;

            if (mp.State != _lastState)
            {
                _lastState = mp.State;
                _lastStatus = mp.StatusMessage ?? "";
                if (mp.State == MpState.InLobby)
                {
                    _playersSig = "";
                }
                if (mp.State != MpState.InLobby && mp.State != MpState.PostMatch)
                {
                    _alignOpen = false;
                    if (_alignPanel != null) _alignPanel.gameObject.SetActive(false);
                }
                Refresh();
            }
            else
            {
                Refresh();
            }

            string status = mp.StatusMessage ?? "";
            if (status.Length > 0 && status != _lastStatus)
            {
                _lastStatus = status;
                if (mp.IsHost && (mp.State == MpState.InLobby)) UI.Toast(status);
            }
            else if (status.Length == 0) _lastStatus = "";

            if (_alignOpen && _alignPanel != null && _alignPanel.gameObject.activeSelf) UpdateMarkerScan();
        }
    }
}
