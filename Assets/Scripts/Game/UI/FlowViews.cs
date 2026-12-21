using Offgrid.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Offgrid.Game
{
    // ============================================================================================ PAUSE

    public sealed class PauseView : UiView
    {
        private Button _restartBtn;
        private Text _subText;

        public void Build(GameApp app, UIRoot ui, Transform layer)
        {
            App = app;
            UI = ui;
            Root = UIKit.Node(layer, "PauseOverlay");
            UIKit.Stretch(Root, 0f, 0f, 0f, 0f);
            Image dim = UIKit.Box(Root, "Dim", ProceduralTextures.RoundedRect(48, 4, Color.white, Color.white, 0), new Color(0f, 0f, 0f, 0.72f), true);
            UIKit.Stretch(ViewKit.RectOf(dim), 0f, 0f, 0f, 0f);

            Image panel = UIKit.Panel(Root, "Panel", new Color(0.055f, 0.08f, 0.118f, 0.98f), 24, UIKit.Line, 2);
            UIKit.Center(ViewKit.RectOf(panel), 0f, 0f, 820f, 700f);
            Text title = UIKit.Label(panel.transform, "Title", "PAUSED", 68, UIKit.Ink, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.TopCenter(ViewKit.RectOf(title), 0f, 34f, 760f, 84f);
            _subText = UIKit.Label(panel.transform, "Sub", "", 26, UIKit.Dim, TextAnchor.UpperCenter);
            UIKit.TopCenter(ViewKit.RectOf(_subText), 0f, 122f, 760f, 36f);

            Button resume = UIKit.Button(panel.transform, "Resume", "RESUME", UIKit.Blue, Color.white, delegate
            {
                app.PlayUiSound(SoundId.UiClick, 0.6f);
                ui.ResumeFromPause();
            }, 36);
            UIKit.TopCenter(ViewKit.RectOf(resume), 0f, 190f, 640f, 96f);

            _restartBtn = UIKit.Button(panel.transform, "Restart", "RESTART MATCH", UIKit.Panel2, UIKit.Ink, delegate
            {
                if (app.Mp != null && app.Mp.InMatch)
                {
                    ui.Toast("Restart is not available in a multiplayer match.");
                    return;
                }
                app.PlayUiSound(SoundId.UiConfirm, 0.6f);
                ui.ResumeFromPause();
                app.RestartSolo();
            }, 32, UIKit.Line);
            UIKit.TopCenter(ViewKit.RectOf(_restartBtn), 0f, 302f, 640f, 88f);

            Button quit = UIKit.Button(panel.transform, "Quit", "LEAVE MATCH TO MENU", UIKit.Panel2, UIKit.Ink, delegate
            {
                app.PlayUiSound(SoundId.UiBack, 0.6f);
                ui.ResumeFromPause();
                app.ReturnToMenu();
            }, 32, UIKit.Line);
            UIKit.TopCenter(ViewKit.RectOf(quit), 0f, 406f, 640f, 88f);

            Text hints = UIKit.Label(panel.transform, "Hints",
                "Touch: drag on the screen to look, hold FIRE to shoot.\nSimulator: WASD move, hold right mouse button to look, SPACE fire, R reload, TAB swap, 1-4 equipment, ESC pause.",
                22, UIKit.Muted, TextAnchor.UpperCenter, FontStyle.Normal, true);
            UIKit.BottomCenter(ViewKit.RectOf(hints), 0f, 40f, 720f, 120f);

            Root.gameObject.SetActive(false);
        }

        public void Open()
        {
            bool multiplayer = App != null && App.Mp != null && App.Mp.InMatch;
            if (_restartBtn != null) _restartBtn.gameObject.SetActive(!multiplayer);
            if (_subText != null) _subText.text = multiplayer ? "Local pause. The match keeps running for other players." : "The match is paused.";
            Root.gameObject.SetActive(true);
        }
    }

    // ============================================================================================ RESULTS

    public sealed class ResultsView : UiView
    {
        private Text _titleText;
        private Text _reasonText;
        private RectTransform _content;
        private Text _coinsText;
        private Button _retryBtn;
        private Button _lobbyBtn;
        private Button _menuBtn;
        private MatchClaimResult _claim;
        private MatchResultInput _input;
        private string _reason = "";
        private bool _flashPlayed;
        private MpState _shownMpState;

        public void Build(GameApp app, UIRoot ui, Transform layer)
        {
            App = app;
            UI = ui;
            Root = ViewKit.CreateRoot(layer, "Results");
            RectTransform root = Root;
            ViewKit.TopBar(root, "MATCH RESULTS", "Rewards are locked to this match and can only be claimed once.", ui, null, out _coinsText);

            _titleText = UIKit.Label(root, "Title", "VICTORY", 92, UIKit.Green, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.TopCenter(ViewKit.RectOf(_titleText), 0f, 156f, 1600f, 110f);
            _reasonText = UIKit.Label(root, "Reason", "", 30, UIKit.Dim, TextAnchor.UpperCenter);
            UIKit.TopCenter(ViewKit.RectOf(_reasonText), 0f, 270f, 1600f, 40f);

            _content = UIKit.Node(root, "Content");
            UIKit.TopLeft(_content, 140f, 330f, 1640f, 580f);

            _retryBtn = UIKit.Button(root, "Retry", "RESTART", UIKit.Orange, Color.white, delegate
            {
                app.PlayUiSound(SoundId.UiConfirm, 0.6f);
                app.RestartSolo();
            }, 36, new Color(1f, 0.75f, 0.4f, 1f));
            UIKit.BottomRight(ViewKit.RectOf(_retryBtn), 440f, 44f, 400f, 96f);

            _lobbyBtn = UIKit.Button(root, "Lobby", "RETURN TO LOBBY", UIKit.Orange, Color.white, delegate
            {
                app.PlayUiSound(SoundId.UiConfirm, 0.6f);
                app.RequestReturnToLobby();
            }, 34, new Color(1f, 0.75f, 0.4f, 1f));
            UIKit.BottomRight(ViewKit.RectOf(_lobbyBtn), 440f, 44f, 460f, 96f);
            _lobbyBtn.gameObject.SetActive(false);

            _menuBtn = UIKit.Button(root, "Menu", "MAIN MENU", UIKit.Blue, Color.white, delegate
            {
                app.PlayUiSound(SoundId.UiBack, 0.6f);
                app.ReturnToMenu();
            }, 36);
            UIKit.BottomRight(ViewKit.RectOf(_menuBtn), 24f, 44f, 400f, 96f);
        }

        public void SetData(MatchClaimResult claim, MatchResultInput input, string reason)
        {
            _claim = claim;
            _input = input;
            _reason = reason ?? "";
            _flashPlayed = false;
        }

        public override void Show()
        {
            base.Show();
            _shownMpState = App != null && App.Mp != null ? App.Mp.State : MpState.Offline;
            if (!_flashPlayed && _claim != null && _claim.LevelUps != null && _claim.LevelUps.Count > 0)
            {
                _flashPlayed = true;
                LevelUpEvent last = _claim.LevelUps[_claim.LevelUps.Count - 1];
                UI.Flash("LEVEL UP!  LEVEL " + last.NewLevel, UIKit.Gold, 2.2f);
                if (App != null && App.Audio != null) App.Audio.Play(SoundId.LevelUp, 0.85f);
            }
        }

        /// <summary>Refreshes the buttons when the room state changes (for example, the host closes the room).</summary>
        public override void Tick(float dt)
        {
            if (_input == null || App == null || App.Mp == null) return;
            MpState state = App.Mp.State;
            if (state == _shownMpState) return;
            _shownMpState = state;
            Refresh();
        }

        private static string Signed(int value, bool coins)
        {
            if (value == 0) return "";
            return (value > 0 ? "+" : "") + value + (coins ? " coins" : " XP");
        }

        public override void Refresh()
        {
            ViewKit.RefreshCoins(_coinsText, App);
            if (_claim == null || _input == null) return;
            bool multiplayerResult = GameModeRules.IsMultiplayer(_input.Mode);
            if (_retryBtn != null) _retryBtn.gameObject.SetActive(!multiplayerResult);
            if (_lobbyBtn != null)
            {
                // Return to lobby works while the room is still connected after the match.
                bool canReturn = multiplayerResult && App.Mp != null && App.Mp.State == MpState.PostMatch;
                _lobbyBtn.gameObject.SetActive(canReturn);
            }

            bool won = _input.Won;
            string title;
            Color titleColor;
            if (_input.Mode == GameMode.Training) { title = "TRAINING COMPLETE"; titleColor = UIKit.Blue; }
            else if (won) { title = "VICTORY"; titleColor = UIKit.Green; }
            else if (_claim.Reward != null && _claim.Reward.Eligible && _input.Completed && _input.Mode != GameMode.Missions) { title = "MATCH COMPLETE"; titleColor = UIKit.Blue; }
            else { title = "DEFEAT"; titleColor = UIKit.Red; }
            if (_input.Mode == GameMode.Missions && _input.Completed && !won) { title = "MISSION FAILED"; titleColor = UIKit.Red; }
            _titleText.text = title;
            _titleText.color = titleColor;
            _reasonText.text = _reason;

            UIKit.Clear(_content);
            float y = 0f;

            // Meta line. Endless Zombie Horde counts cleared levels instead of waves.
            string clearedLabel = GameModeRules.IsEndless(_input.Mode) ? "  |  Levels " : "  |  Waves ";
            string meta = UIKit.ModeName(_input.Mode) + "  |  " + CombatMath.DifficultyName(_input.Difficulty) + "  |  Eliminations " + _input.Eliminations + "  |  Deaths " + _input.Deaths
                + clearedLabel + _input.WavesCleared + "  |  Score " + _input.Score + "  |  Time " + UIKit.Time(_input.DurationSeconds);
            Text metaText = UIKit.Label(_content, "Meta", meta, 25, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(metaText), 0f, y, 1640f, 36f);
            y += 54f;

            Image panel = UIKit.Panel(_content, "RewardPanel", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.TopLeft(ViewKit.RectOf(panel), 0f, y, 1640f, 400f);
            float py = 20f;
            MatchReward reward = _claim.Reward;
            Text head = UIKit.Label(panel.transform, "Head", "REWARD BREAKDOWN", 26, UIKit.Gold, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(head), 28f, py, 800f, 34f);
            py += 44f;

            if (reward == null || !reward.Eligible)
            {
                string why = reward != null && !string.IsNullOrEmpty(reward.IneligibleReason) ? reward.IneligibleReason : (_claim.Message ?? "No rewards for this match.");
                if (reward != null && reward.AlreadyClaimed) why = "Rewards for this match were already claimed.";
                Text no = UIKit.Label(panel.transform, "NoReward", "No rewards: " + why, 26, UIKit.Orange, TextAnchor.UpperLeft, FontStyle.Normal, true);
                UIKit.TopLeft(ViewKit.RectOf(no), 28f, py, 1580f, 80f);
                py += 90f;
            }
            else
            {
                for (int i = 0; i < reward.Lines.Count && py < 290f; i++)
                {
                    RewardLine line = reward.Lines[i];
                    Text label = UIKit.Label(panel.transform, "Line" + i, line.Label ?? "", 24, UIKit.Ink, TextAnchor.MiddleLeft);
                    UIKit.TopLeft(ViewKit.RectOf(label), 28f, py, 900f, 34f);
                    Text c = UIKit.Label(panel.transform, "LineC" + i, Signed(line.Coins, true), 24, UIKit.Gold, TextAnchor.MiddleRight, FontStyle.Bold);
                    UIKit.TopLeft(ViewKit.RectOf(c), 940f, py, 330f, 34f);
                    Text x = UIKit.Label(panel.transform, "LineX" + i, Signed(line.Xp, false), 24, UIKit.Blue, TextAnchor.MiddleRight, FontStyle.Bold);
                    UIKit.TopLeft(ViewKit.RectOf(x), 1280f, py, 330f, 34f);
                    py += 38f;
                }
                Text total = UIKit.Label(panel.transform, "Total", "TOTAL:  +" + reward.TotalCoins + " OFFGRID COINS    +" + reward.TotalXp + " XP", 28, UIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIKit.BottomLeft(ViewKit.RectOf(total), 28f, 18f, 1100f, 38f);

                string extras = "";
                for (int i = 0; i < _claim.CasesGranted.Count; i++)
                {
                    CaseDef cd = App.Catalog.FindCase(_claim.CasesGranted[i]);
                    extras += "\nCASE EARNED: " + (cd != null ? cd.DisplayName : _claim.CasesGranted[i]);
                }
                if (extras.Length > 0)
                {
                    Text extraText = UIKit.Label(panel.transform, "Extras", extras.TrimStart('\n'), 24, UIKit.Orange, TextAnchor.LowerRight, FontStyle.Bold);
                    UIKit.BottomRight(ViewKit.RectOf(extraText), 28f, 14f, 600f, 80f);
                }
            }
            y += 416f;

            string notes = "";
            if (_claim.LevelUps != null)
            {
                for (int i = 0; i < _claim.LevelUps.Count; i++)
                {
                    LevelUpEvent lu = _claim.LevelUps[i];
                    notes += "LEVEL UP -> LEVEL " + lu.NewLevel;
                    if (!string.IsNullOrEmpty(lu.Title)) notes += ": " + lu.Title;
                    if (lu.CoinsAwarded > 0) notes += " (+" + lu.CoinsAwarded + " coins)";
                    if (!string.IsNullOrEmpty(lu.CaseAwarded))
                    {
                        CaseDef cd = App.Catalog.FindCase(lu.CaseAwarded);
                        notes += " (+" + (cd != null ? cd.DisplayName : lu.CaseAwarded) + ")";
                    }
                    notes += "\n";
                }
            }
            if (_claim.AchievementsUnlocked != null)
            {
                for (int i = 0; i < _claim.AchievementsUnlocked.Count; i++)
                {
                    AchievementDef a = _claim.AchievementsUnlocked[i];
                    notes += "ACHIEVEMENT UNLOCKED: " + a.DisplayName + " (+" + a.RewardCoins + " coins)";
                    if (!string.IsNullOrEmpty(a.RewardCaseId))
                    {
                        CaseDef cd = App.Catalog.FindCase(a.RewardCaseId);
                        notes += " (+" + (cd != null ? cd.DisplayName : a.RewardCaseId) + ")";
                    }
                    notes += "\n";
                }
            }
            if (notes.Length > 0)
            {
                Text noteText = UIKit.Label(_content, "Notes", notes.TrimEnd('\n'), 26, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold, true);
                UIKit.TopLeft(ViewKit.RectOf(noteText), 20f, y, 1600f, 150f);
            }
        }
    }

    // ============================================================================================ SETTINGS

    public sealed class SettingsView : UiView
    {
        private Text _coinsText;
        private Text _sensValue, _masterValue, _sfxValue, _customWValue, _customDValue;
        private Button _hapticsBtn, _fpsBtn, _qualityBtn;
        private readonly Button[] _presetBtns = new Button[4];
        private RectTransform _confirmOverlay;
        private SettingsData S { get { return App.Save.Settings; } }

        public void Build(GameApp app, UIRoot ui, Transform layer)
        {
            App = app;
            UI = ui;
            Root = ViewKit.CreateRoot(layer, "Settings");
            RectTransform root = Root;
            ViewKit.TopBar(root, "SETTINGS", "Changes apply immediately and are saved on this device.", ui, delegate
            {
                app.PlayUiSound(SoundId.UiBack, 0.6f);
                app.ApplySettings();
                ui.ShowMainMenu();
            }, out _coinsText);

            // Left column: controls & audio
            Image left = UIKit.Panel(root, "LeftPanel", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.TopLeft(ViewKit.RectOf(left), 60f, 160f, 880f, 800f);
            Text lHead = UIKit.Label(left.transform, "Head", "CONTROLS & AUDIO", 30, UIKit.Blue, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(lHead), 30f, 22f, 600f, 38f);

            float y = 84f;
            _sensValue = AddSlider(left.transform, "Aim sensitivity", ref y, 0.3f, 2.5f, S.AimSensitivity, delegate(float v)
            {
                S.AimSensitivity = Mathf.Clamp(v, 0.3f, 2.5f);
                if (_sensValue != null) _sensValue.text = S.AimSensitivity.ToString("0.00") + "x";
                app.NotifySaveChanged();
            });

            _masterValue = AddSlider(left.transform, "Master volume", ref y, 0f, 1f, S.MasterVolume, delegate(float v)
            {
                S.MasterVolume = Mathf.Clamp01(v);
                if (_masterValue != null) _masterValue.text = Mathf.RoundToInt(S.MasterVolume * 100f) + "%";
                if (app.Audio != null) app.Audio.ApplySettings(S);
                app.NotifySaveChanged();
            });

            _sfxValue = AddSlider(left.transform, "Sound effects volume", ref y, 0f, 1f, S.SfxVolume, delegate(float v)
            {
                S.SfxVolume = Mathf.Clamp01(v);
                if (_sfxValue != null) _sfxValue.text = Mathf.RoundToInt(S.SfxVolume * 100f) + "%";
                if (app.Audio != null) app.Audio.ApplySettings(S);
                app.NotifySaveChanged();
            });

            y += 16f;
            _hapticsBtn = AddToggle(left.transform, "Haptics (vibration feedback)", y, delegate
            {
                S.HapticsEnabled = !S.HapticsEnabled;
                app.NotifySaveChanged();
                Refresh();
            });
            y += 96f;
            _fpsBtn = AddToggle(left.transform, "Show FPS counter", y, delegate
            {
                S.ShowFps = !S.ShowFps;
                app.NotifySaveChanged();
                Refresh();
            });

            Text note = UIKit.Label(left.transform, "Note", "Touch controls: drag anywhere on the 3D view to look, hold FIRE to shoot. In the desktop simulator use WASD, the right mouse button, SPACE, R, TAB and keys 1-4.", 22, UIKit.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.BottomLeft(ViewKit.RectOf(note), 30f, 26f, 820f, 110f);

            // Right column: battlefield & graphics
            Image right = UIKit.Panel(root, "RightPanel", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.TopRight(ViewKit.RectOf(right), 60f, 160f, 880f, 800f);
            Text rHead = UIKit.Label(right.transform, "Head", "BATTLEFIELD & GRAPHICS", 30, UIKit.Orange, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(rHead), 30f, 22f, 700f, 38f);

            _qualityBtn = UIKit.Button(right.transform, "Quality", "GRAPHICS: BALANCED", UIKit.Panel2, UIKit.Ink, delegate
            {
                S.GraphicsQuality = (S.GraphicsQuality + 1) % 3;
                app.PlayUiSound(SoundId.UiClick, 0.5f);
                Refresh();
            }, 26, UIKit.Line);
            UIKit.TopLeft(ViewKit.RectOf(_qualityBtn), 30f, 76f, 820f, 70f);

            Text presetLabel = UIKit.Label(right.transform, "PresetLabel", "DEFAULT BOUNDARY PRESET", 24, UIKit.Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(presetLabel), 30f, 164f, 500f, 32f);
            string[] names = { "3 x 3 m", "5 x 5 m", "8 x 8 m", "CUSTOM" };
            for (int i = 0; i < 4; i++)
            {
                int p = i;
                Button b = UIKit.Button(right.transform, "Preset" + i, names[i], UIKit.Panel2, UIKit.Ink, delegate
                {
                    S.BoundaryPreset = p;
                    app.PlayUiSound(SoundId.UiClick, 0.5f);
                    app.NotifySaveChanged();
                    Refresh();
                }, 24, UIKit.Line);
                UIKit.TopLeft(ViewKit.RectOf(b), 30f + i * 207f, 202f, 196f, 62f);
                _presetBtns[i] = b;
            }
            y = 286f;
            _customWValue = AddSlider(right.transform, "Custom width (m)", ref y, 2f, 10f, S.CustomBoundaryWidth, delegate(float v)
            {
                S.CustomBoundaryWidth = Mathf.Clamp(v, 2f, 10f);
                if (_customWValue != null) _customWValue.text = S.CustomBoundaryWidth.ToString("0.0") + " m";
                app.NotifySaveChanged();
            });
            _customDValue = AddSlider(right.transform, "Custom depth (m)", ref y, 2f, 10f, S.CustomBoundaryDepth, delegate(float v)
            {
                S.CustomBoundaryDepth = Mathf.Clamp(v, 2f, 10f);
                if (_customDValue != null) _customDValue.text = S.CustomBoundaryDepth.ToString("0.0") + " m";
                app.NotifySaveChanged();
            });
            Text customNote = UIKit.Label(right.transform, "CustomNote", "Custom size (2-10 m per side) is used when the boundary preset is CUSTOM. Only set a size that your room can track reliably.", 21, UIKit.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(customNote), 30f, 512f, 820f, 60f);

            Button replay = UIKit.Button(right.transform, "Replay", "REPLAY SAFETY BRIEFING", UIKit.Panel2, UIKit.Ink, delegate
            {
                S.TutorialAccepted = false;
                app.PlayUiSound(SoundId.UiClick, 0.5f);
                app.NotifySaveChanged();
                app.SaveNow();
                ui.Toast("The safety briefing will show before your next match.");
            }, 26, UIKit.Line);
            UIKit.TopLeft(ViewKit.RectOf(replay), 30f, 590f, 820f, 70f);

            Button reset = UIKit.Button(right.transform, "Reset", "RESET ALL PROGRESS", UIKit.Panel2, UIKit.Red, delegate
            {
                app.PlayUiSound(SoundId.UiClick, 0.5f);
                _confirmOverlay.gameObject.SetActive(true);
            }, 26, UIKit.Red);
            UIKit.TopLeft(ViewKit.RectOf(reset), 30f, 676f, 820f, 70f);

            Button apply = UIKit.Button(root, "Apply", "SAVE & APPLY", UIKit.Blue, Color.white, delegate
            {
                app.PlayUiSound(SoundId.UiConfirm, 0.7f);
                app.ApplySettings();
                ui.Toast("Settings saved.");
                Refresh();
            }, 34);
            UIKit.BottomRight(ViewKit.RectOf(apply), 60f, 36f, 460f, 90f);
            Text saveNote = UIKit.Label(root, "SaveNote", "Settings are stored in the local save file. The safety briefing setting is saved too.", 22, UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.BottomLeft(ViewKit.RectOf(saveNote), 64f, 56f, 1200f, 34f);

            // Reset confirmation overlay
            _confirmOverlay = UIKit.Node(root, "ConfirmOverlay");
            UIKit.Stretch(_confirmOverlay, 0f, 0f, 0f, 0f);
            Image dim = UIKit.Box(_confirmOverlay, "Dim", ProceduralTextures.RoundedRect(48, 4, Color.white, Color.white, 0), new Color(0f, 0f, 0f, 0.78f), true);
            UIKit.Stretch(ViewKit.RectOf(dim), 0f, 0f, 0f, 0f);
            Image box = UIKit.Panel(_confirmOverlay, "Box", new Color(0.08f, 0.1f, 0.14f, 0.99f), 22, UIKit.Red, 2);
            UIKit.Center(ViewKit.RectOf(box), 0f, 0f, 860f, 380f);
            Text q = UIKit.Label(box.transform, "Question", "RESET ALL PROGRESS?", 44, UIKit.Red, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.TopCenter(ViewKit.RectOf(q), 0f, 36f, 800f, 56f);
            Text body = UIKit.Label(box.transform, "Body", "This deletes your local profile: level, coins, weapons, cases, achievements, statistics and settings. This cannot be undone.", 26, UIKit.Ink, TextAnchor.UpperCenter, FontStyle.Normal, true);
            UIKit.TopCenter(ViewKit.RectOf(body), 0f, 112f, 760f, 110f);
            Button confirm = UIKit.Button(box.transform, "Confirm", "YES, RESET EVERYTHING", UIKit.Red, Color.white, delegate
            {
                _confirmOverlay.gameObject.SetActive(false);
                app.ResetProgress();
                app.PlayUiSound(SoundId.Error, 0.6f);
                ui.Toast("Progress reset. A new profile was created.");
                Refresh();
            }, 28);
            UIKit.BottomRight(ViewKit.RectOf(confirm), 390f, 30f, 380f, 76f);
            Button cancel = UIKit.Button(box.transform, "Cancel", "CANCEL", UIKit.Panel2, UIKit.Ink, delegate
            {
                app.PlayUiSound(SoundId.UiBack, 0.5f);
                _confirmOverlay.gameObject.SetActive(false);
            }, 28, UIKit.Line);
            UIKit.BottomLeft(ViewKit.RectOf(cancel), 30f, 30f, 340f, 76f);
            _confirmOverlay.gameObject.SetActive(false);
        }

        private Text AddSlider(Transform parent, string label, ref float y, float min, float max, float value, UnityEngine.Events.UnityAction<float> onChanged)
        {
            Text name = UIKit.Label(parent, "L_" + label, label, 26, UIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(name), 30f, y, 500f, 36f);
            Text val = UIKit.Label(parent, "V_" + label, "", 26, UIKit.Dim, TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(val), 600f, y, 250f, 36f);
            Slider slider = UIKit.Slider(parent, "S_" + label, min, max, value, onChanged);
            UIKit.TopLeft(ViewKit.RectOf(slider), 30f, y + 40f, 820f, 44f);
            y += 102f;
            return val;
        }

        private Button AddToggle(Transform parent, string label, float y, UnityEngine.Events.UnityAction onClick)
        {
            Button b = UIKit.Button(parent, "Toggle_" + label, label, UIKit.Panel2, UIKit.Ink, onClick, 26, UIKit.Line);
            UIKit.TopLeft(ViewKit.RectOf(b), 30f, y, 820f, 70f);
            return b;
        }

        public override void Refresh()
        {
            if (App == null || App.Save == null) return;
            ViewKit.RefreshCoins(_coinsText, App);
            SettingsData s = App.Save.Settings;
            if (_sensValue != null) _sensValue.text = s.AimSensitivity.ToString("0.00") + "x";
            if (_masterValue != null) _masterValue.text = Mathf.RoundToInt(s.MasterVolume * 100f) + "%";
            if (_sfxValue != null) _sfxValue.text = Mathf.RoundToInt(s.SfxVolume * 100f) + "%";
            if (_customWValue != null) _customWValue.text = s.CustomBoundaryWidth.ToString("0.0") + " m";
            if (_customDValue != null) _customDValue.text = s.CustomBoundaryDepth.ToString("0.0") + " m";
            if (_hapticsBtn != null) UIKit.SetButton(_hapticsBtn, "Haptics (vibration feedback): " + (s.HapticsEnabled ? "ON" : "OFF"), true, UIKit.Panel2);
            if (_fpsBtn != null) UIKit.SetButton(_fpsBtn, "Show FPS counter: " + (s.ShowFps ? "ON" : "OFF"), true, UIKit.Panel2);
            if (_qualityBtn != null)
            {
                string q = s.GraphicsQuality == 0 ? "PERFORMANCE" : (s.GraphicsQuality == 1 ? "BALANCED" : "QUALITY");
                UIKit.SetButton(_qualityBtn, "GRAPHICS QUALITY: " + q, true, UIKit.Panel2);
            }
            for (int i = 0; i < 4; i++)
            {
                bool active = i == s.BoundaryPreset;
                Image bg = _presetBtns[i] != null ? _presetBtns[i].GetComponent<Image>() : null;
                if (bg != null) bg.sprite = active ? UIKit.BoxSpriteBordered(UIKit.Blue, UIKit.Blue, 14, 2) : UIKit.BoxSpriteBordered(UIKit.Panel2, UIKit.Line, 14, 2);
                UiButtonRef reff = UIKit.Ref(_presetBtns[i]);
                if (reff != null) reff.Label.color = active ? Color.white : UIKit.Dim;
            }
            if (_confirmOverlay != null) _confirmOverlay.gameObject.SetActive(false);
        }
    }
}
