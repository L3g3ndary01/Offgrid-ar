using Offgrid.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Offgrid.Game
{
    /// <summary>Shared building blocks for the menu screens (top bar, currency chip, cards).</summary>
    public static class ViewKit
    {
        public static RectTransform RectOf(Component c)
        {
            return c.gameObject.GetComponent<RectTransform>();
        }

        public static RectTransform CreateRoot(Transform layer, string name)
        {
            RectTransform root = UIKit.Node(layer, name);
            UIKit.Background(root);
            root.gameObject.SetActive(false);
            return root;
        }

        /// <summary>Creates the top bar with a title, optional subtitle, optional back button and a coin chip.</summary>
        public static Image TopBar(RectTransform root, string title, string subtitle, UIRoot ui, UnityAction onBack, out Text coinsText)
        {
            coinsText = null;
            Image bar = UIKit.Panel(root, "TopBar", new Color(0.043f, 0.063f, 0.094f, 0.97f), 0);
            UIKit.TopStretch(RectOf(bar), 0f, 128f);
            Image accent = UIKit.Box(bar.transform, "AccentLine", ProceduralTextures.VerticalGradient(8, 4, new Color(0.18f, 0.55f, 1f, 0.95f), new Color(1f, 0.48f, 0.1f, 0.95f)), Color.white);
            UIKit.BottomStretch(RectOf(accent), 0f, 4f);
            accent.raycastTarget = false;

            float left = onBack != null ? 246f : 44f;
            RectTransform titleRt = UIKit.Node(bar.transform, "TitleBlock");
            UIKit.LeftCenter(titleRt, left, 0f, 1150f, 112f);
            Text t = UIKit.Label(titleRt, "Title", title, 48, UIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.TopLeft(RectOf(t), 0f, 12f, 1150f, 58f);
            Text s = UIKit.Label(titleRt, "Subtitle", subtitle ?? "", 22, UIKit.Dim, TextAnchor.MiddleLeft);
            UIKit.BottomLeft(RectOf(s), 2f, 14f, 1150f, 30f);

            if (onBack != null)
            {
                Button back = UIKit.Button(bar.transform, "BackButton", "< BACK", UIKit.Panel2, UIKit.Ink, onBack, 26, UIKit.Line);
                UIKit.LeftCenter(RectOf(back), 26f, 0f, 194f, 78f);
            }

            Image chip = UIKit.Panel(bar.transform, "CoinsChip", new Color(0.09f, 0.12f, 0.17f, 1f), 26, UIKit.Gold, 2);
            UIKit.RightCenter(RectOf(chip), 26f, 0f, 380f, 68f);
            coinsText = UIKit.Label(chip.transform, "Value", "OFFGRID COINS  0", 25, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(RectOf(coinsText), 14f, 14f, 4f, 4f);
            return bar;
        }

        public static void RefreshCoins(Text coinsText, GameApp app)
        {
            if (coinsText != null && app != null && app.Save != null) coinsText.text = "OFFGRID COINS  " + UIKit.Coins(app.Save.Wallet.Coins);
        }

        public static Button TabButton(Transform parent, string label, bool active, UnityAction onClick, float width)
        {
            Button b = UIKit.Button(parent, "Tab_" + label, label, active ? UIKit.Blue : UIKit.Panel2, active ? Color.white : UIKit.Dim, onClick, 24, active ? UIKit.Blue : UIKit.Line);
            return b;
        }

        public static string ModeTagline(GameMode mode)
        {
            switch (mode)
            {
                case GameMode.Training: return "Learn to aim.\nNo risk, small XP.";
                case GameMode.Survival: return "Endless waves.\nHow long can you hold?";
                case GameMode.Elimination: return "Five set waves.\nClear them all.";
                case GameMode.Missions: return "Five objectives.\nBonus coin rewards.";
                case GameMode.DroneSurvival: return "Rushers and gunships.\nSurvive the swarm.";
                case GameMode.SoloZombieHorde: return "Endless zombies.\nNo final level.";
            }
            return "";
        }

        public static string ModeDescription(GameMode mode)
        {
            switch (mode)
            {
                case GameMode.Training:
                    return "Practice range against slow target drones for 90 seconds. Training pays a small capped XP amount only: no coins and no case. Use it to test weapons, reloads and equipment.";
                case GameMode.Survival:
                    return "Endless waves of Scout, Combat, Heavy and Elite drones. Clear a wave to earn wave rewards. Enemy health, damage and speed rise with every wave. Play until you are destroyed.";
                case GameMode.Elimination:
                    return "A five-wave gauntlet. Wave 1: Scouts. Wave 2: Scouts and Combat drones. Wave 3: adds a Heavy drone. Wave 4: Heavies and Combat drones. Wave 5: an Elite drone with escorts. Clear all five waves to win.";
                case GameMode.Missions:
                    return "Pick one of five missions. Each mission has its own objective, time limit, waves and bonus coins. Mission difficulty is set by the mission itself.";
                case GameMode.DroneSurvival:
                    return "Scout drones become low-flying rushers that ram you at close range. Combat, Heavy and Elite drones cover them from behind. Survive as many waves as you can.";
                case GameMode.SoloZombieHorde:
                    return "Endless levels of zombies: Walkers, Runners, Spitters and Brutes. Each level adds more zombies, and zombie health and damage rise with no cap. There is no time limit. Clear a level to start the next one. The run ends when you are destroyed. Best level is saved to your profile.";
            }
            return "";
        }

        public static string DifficultyName(int difficulty)
        {
            return CombatMath.DifficultyName(difficulty);
        }
    }

    // ============================================================================================ MAIN MENU

    public sealed class MainMenuView : UiView
    {
        private Text _nameText;
        private Text _levelText;
        private Text _xpText;
        private Image _xpFill;
        private Text _coinsText;
        private Text _dailyTitle;
        private Text _dailyDesc;
        private Text _dailyProgress;
        private Image _dailyFill;
        private Text _dailyReward;
        private Button _dailyBtn;
        private Text _unlockText;

        public void Build(GameApp app, UIRoot ui, Transform layer)
        {
            App = app;
            UI = ui;
            Root = ViewKit.CreateRoot(layer, "MainMenu");
            RectTransform root = Root;

            Text title = UIKit.Label(root, "Title", "OFFGRID AR", 116, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(title), 96f, 56f, 1100f, 130f);
            Text subtitle = UIKit.Label(root, "Subtitle", "OFFLINE AUGMENTED REALITY COMBAT", 28, UIKit.Orange, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(subtitle), 102f, 188f, 1100f, 36f);

            // Player card
            Image card = UIKit.Panel(root, "PlayerCard", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.TopLeft(ViewKit.RectOf(card), 96f, 250f, 820f, 150f);
            _nameText = UIKit.Label(card.transform, "Name", "OPERATOR", 34, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(_nameText), 26f, 18f, 520f, 42f);
            _levelText = UIKit.Label(card.transform, "Level", "LEVEL 1", 28, UIKit.Blue, TextAnchor.UpperRight, FontStyle.Bold);
            UIKit.TopRight(ViewKit.RectOf(_levelText), 24f, 20f, 300f, 38f);
            Image xpBg = UIKit.Box(card.transform, "XpBg", UIKit.BoxSprite(UIKit.Panel3, 8), Color.white);
            UIKit.BottomLeft(ViewKit.RectOf(xpBg), 26f, 44f, 610f, 22f);
            _xpFill = UIKit.Box(xpBg.transform, "XpFill", UIKit.BoxSprite(UIKit.Blue, 8), Color.white);
            UIKit.Stretch(ViewKit.RectOf(_xpFill), 2f, 2f, 2f, 2f);
            ViewKit.RectOf(_xpFill).pivot = new Vector2(0f, 0.5f);
            _xpText = UIKit.Label(card.transform, "XpText", "", 22, UIKit.Dim, TextAnchor.LowerRight, FontStyle.Bold);
            UIKit.BottomRight(ViewKit.RectOf(_xpText), 24f, 16f, 300f, 28f);

            // Primary play button
            Button solo = UIKit.Button(root, "PlaySolo", "PLAY SOLO", UIKit.Orange, Color.white, delegate
            {
                app.PlayUiSound(SoundId.UiConfirm, 0.6f);
                ui.ShowSoloSetup();
            }, 44, new Color(1f, 0.75f, 0.4f, 1f));
            UIKit.TopLeft(ViewKit.RectOf(solo), 96f, 430f, 820f, 112f);

            // Secondary button grid
            string[] labels = { "MULTIPLAYER", "ARMORY", "MARKETPLACE", "INVENTORY", "CASES", "PLAYER PROFILE", "SETTINGS", "" };
            float startX = 96f, startY = 562f, width = 400f, height = 86f, gapX = 20f, gapY = 14f;
            for (int i = 0; i < labels.Length; i++)
            {
                if (labels[i].Length == 0) continue;
                int index = i;
                Color fill = index == 0 ? UIKit.Blue : UIKit.Panel2;
                Color border = index == 0 ? UIKit.Blue : UIKit.Line;
                Button b = UIKit.Button(root, "Menu" + i, labels[i], fill, UIKit.Ink, delegate
                {
                    app.PlayUiSound(SoundId.UiClick, 0.6f);
                    switch (index)
                    {
                        case 0: app.OpenMultiplayerView(); break;
                        case 1: ui.ShowArmory(); break;
                        case 2: ui.ShowMarketplace(); break;
                        case 3: ui.ShowInventory(); break;
                        case 4: ui.ShowCases(); break;
                        case 5: ui.ShowProfile(); break;
                        case 6: ui.ShowSettings(); break;
                    }
                }, 28, border);
                UIKit.TopLeft(ViewKit.RectOf(b), startX + (i % 2) * (width + gapX), startY + (i / 2) * (height + gapY), width, height);
            }

            Text version = UIKit.Label(root, "Version", "v1.0.0  |  OFFLINE SOLO + 8-PLAYER LAN", 20, UIKit.Muted, TextAnchor.LowerLeft);
            UIKit.BottomLeft(ViewKit.RectOf(version), 100f, 22f, 820f, 28f);

            // ---- right column
            Image daily = UIKit.Panel(root, "DailyPanel", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.TopRight(ViewKit.RectOf(daily), 96f, 150f, 760f, 330f);
            Text dHead = UIKit.Label(daily.transform, "Head", "DAILY CHALLENGE", 26, UIKit.Gold, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(dHead), 28f, 22f, 500f, 34f);
            _dailyTitle = UIKit.Label(daily.transform, "Title", "", 40, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(_dailyTitle), 28f, 62f, 700f, 50f);
            _dailyDesc = UIKit.Label(daily.transform, "Desc", "", 26, UIKit.Dim, TextAnchor.UpperLeft);
            UIKit.TopLeft(ViewKit.RectOf(_dailyDesc), 28f, 118f, 700f, 34f);
            Image dBarBg = UIKit.Box(daily.transform, "BarBg", UIKit.BoxSprite(UIKit.Panel3, 8), Color.white);
            UIKit.TopLeft(ViewKit.RectOf(dBarBg), 28f, 166f, 700f, 22f);
            _dailyFill = UIKit.Box(dBarBg.transform, "Fill", UIKit.BoxSprite(UIKit.Gold, 8), Color.white);
            UIKit.Stretch(ViewKit.RectOf(_dailyFill), 2f, 2f, 2f, 2f);
            ViewKit.RectOf(_dailyFill).pivot = new Vector2(0f, 0.5f);
            _dailyProgress = UIKit.Label(daily.transform, "Progress", "0 / 20", 22, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(_dailyProgress), 28f, 196f, 400f, 28f);
            _dailyReward = UIKit.Label(daily.transform, "Reward", "", 22, UIKit.Gold, TextAnchor.UpperRight, FontStyle.Bold);
            UIKit.TopRight(ViewKit.RectOf(_dailyReward), 28f, 196f, 420f, 28f);
            _dailyBtn = UIKit.Button(daily.transform, "Claim", "CLAIM REWARD", UIKit.Gold, new Color(0.08f, 0.06f, 0.02f, 1f), ClaimDaily, 28);
            UIKit.BottomRight(ViewKit.RectOf(_dailyBtn), 28f, 22f, 300f, 74f);
            Text dNote = UIKit.Label(daily.transform, "Note", "Resets every day (UTC).\nProgress comes from completed matches.", 20, UIKit.Muted, TextAnchor.LowerLeft);
            UIKit.BottomLeft(ViewKit.RectOf(dNote), 28f, 24f, 380f, 60f);

            Image unlock = UIKit.Panel(root, "UnlockPanel", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.TopRight(ViewKit.RectOf(unlock), 96f, 504f, 760f, 190f);
            Text uHead = UIKit.Label(unlock.transform, "Head", "NEXT UNLOCKS", 26, UIKit.Blue, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(uHead), 28f, 20f, 500f, 34f);
            _unlockText = UIKit.Label(unlock.transform, "Text", "", 24, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(_unlockText), 28f, 62f, 700f, 116f);

            Image info = UIKit.Panel(root, "InfoPanel", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.TopRight(ViewKit.RectOf(info), 96f, 718f, 760f, 190f);
            Text iHead = UIKit.Label(info.transform, "Head", "FIELD NOTES", 26, UIKit.Orange, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(iHead), 28f, 20f, 500f, 34f);
            Text iText = UIKit.Label(info.transform, "Text",
                "All weapons, drones and effects are fictional. All combat is virtual.\nSolo modes work with no network. Multiplayer uses a phone hotspot or a local Wi-Fi router with no internet.\nNever run, and never walk backwards while looking at your phone.", 21, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(iText), 28f, 62f, 700f, 118f);
        }

        private void ClaimDaily()
        {
            if (App == null) return;
            SaveData save = App.Save;
            if (!DailyChallengeService.CanClaim(save, App.Catalog, App.NowUnix))
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast("Daily challenge is not complete yet.");
                return;
            }
            int levelBefore = ProgressionService.GetLevel(save, App.Catalog);
            OperationResult r = DailyChallengeService.TryClaim(save, App.Catalog, App.NowUnix);
            if (!r.Success)
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast(r.Message);
                return;
            }
            int levelAfter = ProgressionService.GetLevel(save, App.Catalog);
            App.SaveNow();
            App.NotifySaveChanged();
            App.PlayUiSound(SoundId.Purchase, 0.8f);
            UI.Toast(r.Message);
            UI.Flash("DAILY COMPLETE  +" + App.Catalog.Config.DailyChallengeCoins + " COINS", UIKit.Gold, 1.8f);
            if (levelAfter > levelBefore)
            {
                App.Audio.Play(SoundId.LevelUp, 0.8f);
                UI.Flash("LEVEL UP!  LEVEL " + levelAfter, UIKit.Gold, 2.2f);
            }
            Refresh();
        }

        public override void Refresh()
        {
            if (App == null || App.Save == null) return;
            SaveData save = App.Save;
            EconomyConfig config = App.Catalog.Config;
            int level;
            long into, next;
            float progress = ProgressionService.GetLevelProgress(save.Profile.TotalXp, config, out level, out into, out next);
            _nameText.text = (save.Profile.Username ?? "Operator").ToUpperInvariant();
            _levelText.text = "LEVEL " + level;
            ViewKit.RectOf(_xpFill).localScale = new Vector3(Mathf.Clamp01(progress), 1f, 1f);
            _xpText.text = level >= config.MaxLevel ? "MAX LEVEL" : UIKit.Coins(into) + " / " + UIKit.Coins(next) + " XP";

            DailyChallengeDef daily = DailyChallengeService.GetTodayDef(save, App.Catalog);
            if (daily != null)
            {
                float goal = Mathf.Max(1f, save.DailyChallenge.Goal);
                float prog = Mathf.Clamp(save.DailyChallenge.Progress, 0f, goal);
                _dailyTitle.text = daily.Title.ToUpperInvariant();
                _dailyDesc.text = daily.Description;
                _dailyProgress.text = Mathf.FloorToInt(prog) + " / " + Mathf.RoundToInt(goal);
                ViewKit.RectOf(_dailyFill).localScale = new Vector3(Mathf.Clamp01(prog / goal), 1f, 1f);
                _dailyReward.text = "+" + save.DailyChallenge.RewardCoins + " coins   +" + save.DailyChallenge.RewardXp + " XP";
                bool canClaim = DailyChallengeService.CanClaim(save, App.Catalog, App.NowUnix);
                if (save.DailyChallenge.Claimed)
                {
                    UIKit.SetButton(_dailyBtn, "CLAIMED", false, UIKit.Panel3);
                }
                else if (canClaim)
                {
                    UIKit.SetButton(_dailyBtn, "CLAIM REWARD", true, UIKit.Gold);
                }
                else
                {
                    UIKit.SetButton(_dailyBtn, "IN PROGRESS", false, UIKit.Panel3);
                }
            }

            // Next unlock
            string nextInfo = "";
            for (int i = 0; i < App.Catalog.Milestones.Count; i++)
            {
                LevelMilestoneDef m = App.Catalog.Milestones[i];
                if (m.Level <= level) continue;
                nextInfo = "Level " + m.Level + ": " + m.Title;
                if (m.RewardCoins > 0) nextInfo += "  (+" + m.RewardCoins + " coins)";
                if (!string.IsNullOrEmpty(m.RewardCaseId))
                {
                    CaseDef cd = App.Catalog.FindCase(m.RewardCaseId);
                    if (cd != null) nextInfo += "  (" + cd.DisplayName + ")";
                }
                break;
            }
            _unlockText.text = nextInfo.Length > 0 ? nextInfo + "\nCoins: " + UIKit.Coins(save.Wallet.Coins) + "   |   Weapons owned: " + save.Inventory.OwnedWeapons.Count + " / " + App.Catalog.Weapons.Count : "All level rewards reached. Keep playing for cases and elite weapons.";
        }
    }

    // ============================================================================================ SOLO SETUP

    public sealed class SoloSetupView : UiView
    {
        private Text _coinsText;
        private GameMode _mode = GameMode.Training;
        private int _difficulty;
        private string _missionId = "";
        private int _boundaryPreset;

        private readonly Button[] _modeButtons = new Button[6];
        private readonly Button[] _difficultyButtons = new Button[3];
        private readonly Button[] _sizeButtons = new Button[4];
        private RectTransform _missionContainer;
        private RectTransform _infoContainer;
        private Text _summaryText;
        private readonly System.Collections.Generic.List<Button> _missionButtons = new System.Collections.Generic.List<Button>();
        private bool _built;

        private static readonly GameMode[] Modes = { GameMode.Training, GameMode.Survival, GameMode.Elimination, GameMode.Missions, GameMode.DroneSurvival, GameMode.SoloZombieHorde };

        public void Build(GameApp app, UIRoot ui, Transform layer)
        {
            App = app;
            UI = ui;
            Root = ViewKit.CreateRoot(layer, "SoloSetup");
            RectTransform root = Root;
            ViewKit.TopBar(root, "PLAY SOLO", "Choose a mode, difficulty and battlefield size. Works fully offline.", ui, delegate
            {
                app.PlayUiSound(SoundId.UiBack, 0.6f);
                ui.ShowMainMenu();
            }, out _coinsText);

            // Mode cards
            for (int i = 0; i < Modes.Length; i++)
            {
                GameMode mode = Modes[i];
                Button b = UIKit.Button(root, "Mode_" + mode, ViewKit.ModeTagline(mode).Insert(0, UIKit.ModeName(mode) + "\n").Replace("\n", "\n"), UIKit.Panel2, UIKit.Ink, delegate { SelectMode(mode); }, 26, UIKit.Line);
                UIKit.TopLeft(ViewKit.RectOf(b), 50f + i * 306f, 156f, 286f, 158f);
                _modeButtons[i] = b;
                UiButtonRef reff = UIKit.Ref(b);
                if (reff != null && reff.Label != null) { reff.Label.fontSize = 25; reff.Label.lineSpacing = 1.05f; }
            }

            // Difficulty
            Text diffLabel = UIKit.Label(root, "DiffLabel", "DIFFICULTY", 24, UIKit.Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(diffLabel), 52f, 344f, 300f, 34f);
            for (int i = 0; i < 3; i++)
            {
                int d = i;
                Button b = UIKit.Button(root, "Diff" + i, CombatMath.DifficultyName(i), UIKit.Panel2, UIKit.Ink, delegate { SelectDifficulty(d); }, 26, UIKit.Line);
                UIKit.TopLeft(ViewKit.RectOf(b), 52f + i * 216f, 386f, 204f, 64f);
                _difficultyButtons[i] = b;
            }
            Text diffNote = UIKit.Label(root, "DiffNote", "Recruit: weaker enemies, normal rewards.  Veteran: standard.  Elite: stronger enemies, +50% coins and XP.", 21, UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.TopLeft(ViewKit.RectOf(diffNote), 716f, 394f, 1100f, 32f);

            // Boundary size
            Text sizeLabel = UIKit.Label(root, "SizeLabel", "BATTLEFIELD SIZE", 24, UIKit.Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(sizeLabel), 52f, 474f, 320f, 34f);
            string[] sizeNames = { "3 x 3 m  SOLO", "5 x 5 m  SMALL", "8 x 8 m  LARGE", "CUSTOM" };
            for (int i = 0; i < 4; i++)
            {
                int p = i;
                Button b = UIKit.Button(root, "Size" + i, sizeNames[i], UIKit.Panel2, UIKit.Ink, delegate { SelectSize(p); }, 26, UIKit.Line);
                UIKit.TopLeft(ViewKit.RectOf(b), 52f + i * 286f, 516f, 272f, 64f);
                _sizeButtons[i] = b;
            }
            Text sizeNote = UIKit.Label(root, "SizeNote", "You must stand inside the boundary with about 1 m of clear space around it.", 21, UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.TopLeft(ViewKit.RectOf(sizeNote), 1210f, 524f, 660f, 32f);

            _missionContainer = UIKit.Node(root, "Missions");
            UIKit.TopLeft(_missionContainer, 52f, 606f, 1816f, 340f);
            _infoContainer = UIKit.Node(root, "Info");
            UIKit.TopLeft(_infoContainer, 52f, 606f, 1816f, 340f);

            // Bottom summary and start
            Image bottom = UIKit.Panel(root, "BottomBar", new Color(0.043f, 0.063f, 0.094f, 0.95f), 0);
            UIKit.BottomStretch(ViewKit.RectOf(bottom), 0f, 124f);
            Image line = UIKit.Box(bottom.transform, "Line", UIKit.BoxSprite(UIKit.Line, 0), Color.white);
            UIKit.TopStretch(ViewKit.RectOf(line), 0f, 2f);
            line.raycastTarget = false;
            _summaryText = UIKit.Label(bottom.transform, "Summary", "", 24, UIKit.Dim, TextAnchor.MiddleLeft);
            UIKit.LeftCenter(ViewKit.RectOf(_summaryText), 52f, 0f, 1300f, 90f);
            Button start = UIKit.Button(bottom.transform, "Start", "DEPLOY", UIKit.Orange, Color.white, StartMatch, 38, new Color(1f, 0.75f, 0.4f, 1f));
            UIKit.RightCenter(ViewKit.RectOf(start), 44f, 0f, 420f, 92f);

            _built = true;
        }

        private void SelectMode(GameMode mode)
        {
            _mode = mode;
            if (mode == GameMode.Missions && string.IsNullOrEmpty(_missionId) && App.Catalog.Missions.Count > 0) _missionId = App.Catalog.Missions[0].Id;
            App.PlayUiSound(SoundId.UiClick, 0.5f);
            Refresh();
        }

        private void SelectDifficulty(int difficulty)
        {
            if (_mode == GameMode.Missions) return;
            _difficulty = Mathf.Clamp(difficulty, 0, 2);
            App.PlayUiSound(SoundId.UiClick, 0.5f);
            Refresh();
        }

        private void SelectSize(int preset)
        {
            _boundaryPreset = Mathf.Clamp(preset, 0, 3);
            App.PlayUiSound(SoundId.UiClick, 0.5f);
            Refresh();
        }

        private void StartMatch()
        {
            float width, depth;
            SoloMatchSetup.PresetSize(_boundaryPreset, App.Save.Settings, out width, out depth);
            int difficulty = _difficulty;
            string missionId = "";
            if (_mode == GameMode.Missions)
            {
                MissionDef m = App.Catalog.FindMission(_missionId);
                if (m == null)
                {
                    UI.Toast("Choose a mission first.");
                    return;
                }
                missionId = m.Id;
                difficulty = m.Difficulty;
            }
            var setup = new SoloMatchSetup
            {
                Mode = _mode, Difficulty = difficulty, MissionId = missionId, FieldWidth = width, FieldDepth = depth
            };
            App.PlayUiSound(SoundId.UiConfirm, 0.7f);
            App.RequestSoloStart(setup);
        }

        public override void Show()
        {
            if (App != null && App.Save != null)
            {
                _difficulty = Mathf.Clamp(App.Save.Settings.PreferredDifficulty, 0, 2);
                _boundaryPreset = Mathf.Clamp(App.Save.Settings.BoundaryPreset, 0, 3);
                if (string.IsNullOrEmpty(_missionId) && App.Catalog.Missions.Count > 0) _missionId = App.Catalog.Missions[0].Id;
                _mode = GameMode.Training;
            }
            base.Show();
        }

        public override void Refresh()
        {
            if (!_built) return;
            ViewKit.RefreshCoins(_coinsText, App);
            for (int i = 0; i < Modes.Length; i++)
            {
                bool active = Modes[i] == _mode;
                UiButtonRef reff = UIKit.Ref(_modeButtons[i]);
                if (reff != null)
                {
                    reff.SetFill(active ? UIKit.BlueDark : UIKit.Panel2);
                    reff.Background.sprite = active ? UIKit.BoxSpriteBordered(UIKit.BlueDark, UIKit.Orange, 14, 3) : UIKit.BoxSpriteBordered(UIKit.Panel2, UIKit.Line, 14, 2);
                    reff.Label.color = active ? Color.white : UIKit.Dim;
                }
            }

            bool missionMode = _mode == GameMode.Missions;
            for (int i = 0; i < 3; i++)
            {
                UiButtonRef reff = UIKit.Ref(_difficultyButtons[i]);
                if (reff == null) continue;
                if (missionMode)
                {
                    reff.Background.sprite = UIKit.BoxSprite(UIKit.Surface, 14);
                    reff.Label.color = UIKit.Muted;
                }
                else
                {
                    bool active = i == _difficulty;
                    reff.FillColor = active ? UIKit.Blue : UIKit.Panel2;
                    reff.Background.sprite = active ? UIKit.BoxSpriteBordered(UIKit.Blue, UIKit.Blue, 14, 2) : UIKit.BoxSpriteBordered(UIKit.Panel2, UIKit.Line, 14, 2);
                    reff.Label.color = active ? Color.white : UIKit.Dim;
                }
            }

            float customW = App.Save.Settings.CustomBoundaryWidth;
            float customD = App.Save.Settings.CustomBoundaryDepth;
            for (int i = 0; i < 4; i++)
            {
                bool active = i == _boundaryPreset;
                UiButtonRef reff = UIKit.Ref(_sizeButtons[i]);
                if (reff == null) continue;
                if (i == 3) reff.SetLabel("CUSTOM " + customW.ToString("0.0") + " x " + customD.ToString("0.0") + " m");
                reff.FillColor = active ? UIKit.Blue : UIKit.Panel2;
                reff.Background.sprite = active ? UIKit.BoxSpriteBordered(UIKit.Blue, UIKit.Blue, 14, 2) : UIKit.BoxSpriteBordered(UIKit.Panel2, UIKit.Line, 14, 2);
                reff.Label.color = active ? Color.white : UIKit.Dim;
            }

            UIKit.Clear(_missionContainer);
            UIKit.Clear(_infoContainer);
            if (missionMode)
            {
                _missionContainer.gameObject.SetActive(true);
                _infoContainer.gameObject.SetActive(false);
                _missionButtons.Clear();
                float y = 0f;
                for (int i = 0; i < App.Catalog.Missions.Count; i++)
                {
                    MissionDef m = App.Catalog.Missions[i];
                    bool selected = m.Id == _missionId;
                    MissionDef captured = m;
                    Button b = UIKit.Button(_missionContainer, "Mission_" + m.Id, "", selected ? UIKit.BlueDark : UIKit.Panel2, UIKit.Ink, delegate
                    {
                        _missionId = captured.Id;
                        App.PlayUiSound(SoundId.UiClick, 0.5f);
                        Refresh();
                    }, 24, selected ? UIKit.Orange : UIKit.Line);
                    UIKit.TopLeft(ViewKit.RectOf(b), 0f, y, 1816f, 62f);
                    Text left = UIKit.Label(b.transform, "Left", m.DisplayName.ToUpperInvariant() + "   -   " + m.ObjectiveSummary, 26, selected ? Color.white : UIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                    UIKit.LeftCenter(ViewKit.RectOf(left), 24f, 0f, 900f, 40f);
                    string limit = m.TimeLimitSeconds > 0f ? UIKit.Time(m.TimeLimitSeconds) + " limit" : "No time limit";
                    string right = CombatMath.DifficultyName(m.Difficulty) + "  |  " + limit + "  |  +" + (App.Catalog.Config.MissionCompleteCoins + m.BonusCoins) + " coins";
                    Text rt = UIKit.Label(b.transform, "Right", right, 22, selected ? UIKit.Gold : UIKit.Dim, TextAnchor.MiddleRight, FontStyle.Bold);
                    UIKit.RightCenter(ViewKit.RectOf(rt), 24f, 0f, 820f, 36f);
                    y += 70f;
                }
                MissionDef current = App.Catalog.FindMission(_missionId);
                _summaryText.text = current != null
                    ? "Mission: " + current.Description + "   (" + current.ObjectiveSummary + ", +" + (App.Catalog.Config.MissionCompleteCoins + current.BonusCoins) + " coins on completion)"
                    : "Choose a mission.";
            }
            else
            {
                _missionContainer.gameObject.SetActive(false);
                _infoContainer.gameObject.SetActive(true);
                BuildModeInfo();
                float width, depth;
                SoloMatchSetup.PresetSize(_boundaryPreset, App.Save.Settings, out width, out depth);
                EconomyConfig cfg = App.Catalog.Config;
                string rewards;
                if (_mode == GameMode.Training)
                    rewards = "Rewards: up to " + cfg.TrainingMaxPaidEliminations * cfg.TrainingXpPerElimination + " XP. No coins, no case.";
                else if (_mode == GameMode.SoloZombieHorde)
                    rewards = "Rewards: " + cfg.MatchCompleteCoins + " coins on completion, " + cfg.BotEliminationCoins + " per zombie, " + cfg.WaveSurvivedCoins + " per level, and a Standard Case on completion. No win bonus. Best level is saved to your profile.";
                else
                    rewards = "Rewards: " + cfg.MatchCompleteCoins + " coins + " + cfg.MatchWinCoins + " win bonus, " + cfg.BotEliminationCoins + " per drone, " + cfg.WaveSurvivedCoins + " per wave, and a Standard Case on completion.";
                _summaryText.text = UIKit.ModeName(_mode) + "  |  " + ViewKit.DifficultyName(_difficulty) + "  |  " + width.ToString("0.0") + " x " + depth.ToString("0.0") + " m\n" + rewards;
            }
        }

        private void BuildModeInfo()
        {
            Image info = UIKit.Panel(_infoContainer, "InfoPanel", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.Stretch(ViewKit.RectOf(info), 0f, 0f, 0f, 0f);
            Text head = UIKit.Label(info.transform, "Head", UIKit.ModeName(_mode) + "   -   " + ViewKit.DifficultyName(_difficulty).ToUpperInvariant(), 34, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(head), 32f, 24f, 1200f, 46f);
            Text desc = UIKit.Label(info.transform, "Desc", ViewKit.ModeDescription(_mode), 26, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(desc), 32f, 84f, 1740f, 100f);

            float width, depth;
            SoloMatchSetup.PresetSize(_boundaryPreset, App.Save.Settings, out width, out depth);
            string stats = "Field size: " + width.ToString("0.0") + " m x " + depth.ToString("0.0") + " m\n";
            int preset = Mathf.Clamp(_difficulty, 0, 2);
            float coin = App.Catalog.Config.DifficultyCoinMultipliers[Mathf.Min(preset, App.Catalog.Config.DifficultyCoinMultipliers.Length - 1)];
            float hpMul = CombatMath.DifficultyHealthMultiplier(App.Catalog.Config, preset);
            float dmgMul = CombatMath.DifficultyDamageMultiplier(App.Catalog.Config, preset);
            stats += "Enemy health x" + hpMul.ToString("0.00") + "   Enemy damage x" + dmgMul.ToString("0.00") + "   Coin and XP rewards x" + coin.ToString("0.00") + "\n";
            stats += _mode == GameMode.SoloZombieHorde
                ? "Zombies: Walker (melee, from level 1), Runner (fast melee, level 2), Spitter (ranged, level 3), Brute (tough melee, level 5). Same levels and scaling as co-op Zombie Horde. Up to " + SoloMatchDirector.HordeMaxConcurrentEnemies + " zombies are alive at once (level cap " + CombatMath.MaxZombieHordePerWave + ")."
                : "Drones: Scout (fast, light), Combat (burst fire), Heavy (slow, armoured, no strafing), Elite (fast bursts, high health).";
            Text statsText = UIKit.Label(info.transform, "Stats", stats, 23, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.BottomLeft(ViewKit.RectOf(statsText), 32f, 24f, 1740f, 128f);
        }
    }

    // ============================================================================================ SAFETY TUTORIAL

    public sealed class SafetyTutorialView : UiView
    {
        private bool _accepted;
        private Button _toggleBtn;
        private Text _toggleLabel;
        private Button _continueBtn;

        public void Build(GameApp app, UIRoot ui, Transform layer)
        {
            App = app;
            UI = ui;
            Root = ViewKit.CreateRoot(layer, "SafetyTutorial");
            RectTransform root = Root;

            Text title = UIKit.Label(root, "Title", "SAFETY BRIEFING", 64, UIKit.Orange, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.TopCenter(ViewKit.RectOf(title), 0f, 54f, 1400f, 80f);
            Text sub = UIKit.Label(root, "Sub", "Read this before you start. Your real surroundings come first.", 28, UIKit.Dim, TextAnchor.UpperCenter);
            UIKit.TopCenter(ViewKit.RectOf(sub), 0f, 136f, 1400f, 40f);

            Image panel = UIKit.Panel(root, "Panel", new Color(0.063f, 0.09f, 0.13f, 0.96f), 22, UIKit.Line, 2);
            UIKit.TopCenter(ViewKit.RectOf(panel), 0f, 200f, 1500f, 560f);

            string[] rules =
            {
                "1.  Play in a safe, open space. Remove breakable items, cables, glass and pets from the area.",
                "2.  Never run. Walk slowly and keep one hand free.",
                "3.  Never walk backwards while you look at your phone screen.",
                "4.  Keep about 1 metre of clear space around the battlefield boundary.",
                "5.  Stop if you feel dizzy, tired or sick, or if tracking is lost. Sit down and rest.",
                "6.  AR plane detection does NOT detect every wall, hole, step, object or person. You are responsible for your surroundings.",
                "7.  Virtual combat only. Nothing in this game is a real weapon, projectile or explosive.",
                "8.  Look up from the screen often. Take a short break every 20 minutes."
            };
            for (int i = 0; i < rules.Length; i++)
            {
                Text line = UIKit.Label(panel.transform, "Rule" + i, rules[i], 27, i == 5 ? UIKit.Orange : UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Normal, true);
                UIKit.TopLeft(ViewKit.RectOf(line), 44f, 30f + i * 64f, 1410f, 58f);
            }

            _toggleBtn = UIKit.Button(root, "AcceptToggle", "[  ]  I understand and I will play safely", UIKit.Panel2, UIKit.Ink, ToggleAccepted, 28, UIKit.Line);
            UIKit.TopCenter(ViewKit.RectOf(_toggleBtn), 0f, 790f, 900f, 78f);
            _toggleLabel = UIKit.Ref(_toggleBtn).Label;

            _continueBtn = UIKit.Button(root, "Continue", "CONTINUE", UIKit.Orange, Color.white, delegate
            {
                if (!_accepted) return;
                app.PlayUiSound(SoundId.UiConfirm, 0.8f);
                app.AcceptSafetyTutorial();
            }, 36, new Color(1f, 0.75f, 0.4f, 1f));
            UIKit.TopCenter(ViewKit.RectOf(_continueBtn), 0f, 890f, 640f, 96f);

            Button cancel = UIKit.Button(root, "Cancel", "CANCEL", UIKit.Panel2, UIKit.Dim, delegate
            {
                app.PlayUiSound(SoundId.UiBack, 0.6f);
                app.DeclineSafetyTutorial();
            }, 28, UIKit.Line);
            UIKit.TopCenter(ViewKit.RectOf(cancel), 0f, 1000f, 360f, 64f);
        }

        private void ToggleAccepted()
        {
            _accepted = !_accepted;
            App.PlayUiSound(SoundId.UiClick, 0.6f);
            Refresh();
        }

        public override void Show()
        {
            _accepted = false;
            base.Show();
        }

        public override void Refresh()
        {
            if (_toggleLabel != null) _toggleLabel.text = (_accepted ? "[X]  I understand" : "[  ]  I understand") + " and I will play safely";
            if (_toggleBtn != null)
            {
                Image bg = _toggleBtn.GetComponent<Image>();
                if (bg != null) bg.sprite = _accepted ? UIKit.BoxSpriteBordered(UIKit.BlueDark, UIKit.Blue, 14, 2) : UIKit.BoxSpriteBordered(UIKit.Panel2, UIKit.Line, 14, 2);
            }
            if (_continueBtn != null) UIKit.SetButton(_continueBtn, "CONTINUE", _accepted, UIKit.Orange);
        }
    }

    // ============================================================================================ PLACEMENT

    public sealed class PlacementView : UiView
    {
        private Text _coinsText;
        private Text _instructions;
        private Text _modeLine;
        private Text _statusLine;
        private Text _planesLine;
        private Text _lightLine;
        private Text _warningLine;
        private Image _trackingLight;

        public void Build(GameApp app, UIRoot ui, Transform layer)
        {
            App = app;
            UI = ui;
            Root = ViewKit.CreateRoot(layer, "Placement");
            RectTransform root = Root;
            ViewKit.TopBar(root, "PLACE BATTLEFIELD", "", ui, delegate
            {
                app.PlayUiSound(SoundId.UiBack, 0.6f);
                app.CancelPlacement();
            }, out _coinsText);
            Image panel = UIKit.Panel(root, "Instructions", new Color(0.063f, 0.09f, 0.13f, 0.93f), 20, UIKit.Line, 2);
            UIKit.TopCenter(ViewKit.RectOf(panel), 0f, 150f, 1500f, 250f);
            _instructions = UIKit.Label(panel.transform, "Text", "", 28, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.Stretch(ViewKit.RectOf(_instructions), 34f, 34f, 24f, 24f);

            Image status = UIKit.Panel(root, "Status", new Color(0.063f, 0.09f, 0.13f, 0.93f), 20, UIKit.Line, 2);
            UIKit.BottomCenter(ViewKit.RectOf(status), 0f, 250f, 1500f, 300f);
            _modeLine = UIKit.Label(status.transform, "Mode", "", 28, UIKit.Blue, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(_modeLine), 34f, 20f, 1430f, 36f);
            _statusLine = UIKit.Label(status.transform, "StatusLine", "", 26, UIKit.Ink, TextAnchor.UpperLeft);
            UIKit.TopLeft(ViewKit.RectOf(_statusLine), 34f, 64f, 1430f, 34f);
            _planesLine = UIKit.Label(status.transform, "Planes", "", 26, UIKit.Dim, TextAnchor.UpperLeft);
            UIKit.TopLeft(ViewKit.RectOf(_planesLine), 34f, 106f, 1430f, 34f);
            _lightLine = UIKit.Label(status.transform, "Light", "", 26, UIKit.Dim, TextAnchor.UpperLeft);
            UIKit.TopLeft(ViewKit.RectOf(_lightLine), 34f, 148f, 1430f, 34f);
            _warningLine = UIKit.Label(status.transform, "Warning", "", 24, UIKit.Orange, TextAnchor.UpperLeft, FontStyle.Bold, true);
            UIKit.TopLeft(ViewKit.RectOf(_warningLine), 34f, 194f, 1430f, 86f);

            Button place = UIKit.Button(root, "PlaceHere", "PLACE HERE", UIKit.Orange, Color.white, delegate
            {
                app.PlayUiSound(SoundId.UiClick, 0.6f);
                app.PlaceAtScreenCenter();
            }, 38, new Color(1f, 0.75f, 0.4f, 1f));
            UIKit.BottomCenter(ViewKit.RectOf(place), 0f, 72f, 520f, 104f);

            Button cancel = UIKit.Button(root, "CancelPlacement", "CANCEL", UIKit.Panel2, UIKit.Ink, delegate
            {
                app.PlayUiSound(SoundId.UiBack, 0.6f);
                app.CancelPlacement();
            }, 30, UIKit.Line);
            UIKit.BottomLeft(ViewKit.RectOf(cancel), 60f, 84f, 300f, 80f);
        }

        public void Setup(SoloMatchSetup setup)
        {
            if (setup == null) return;
            _modeLine.text = UIKit.ModeName(setup.Mode) + "  |  " + CombatMath.DifficultyName(setup.Difficulty) + "  |  Battlefield " + setup.FieldWidth.ToString("0.0") + " m x " + setup.FieldDepth.ToString("0.0") + " m";
        }

        public override void Refresh()
        {
            if (App == null) return;
            ViewKit.RefreshCoins(_coinsText, App);
            bool ar = App.AR != null && App.AR.Mode == ArMode.Ar;
            _instructions.text = ar
                ? "AR MODE\n1. Hold the phone and move it slowly over the floor until a flat surface is detected (blue overlay).\n2. Point at the floor inside your free space. Tap the floor, or press PLACE HERE.\n3. The glowing field shows your boundary. You must stand inside it before the match starts."
                : "SIMULATED MODE (no AR device)\n1. Use the RIGHT MOUSE BUTTON to look around, and look down at the tiled floor (or drag on a touch screen).\n2. Click / tap the floor in front of you, or press PLACE HERE.\n3. The glowing field shows the boundary. You will start at the near edge facing the field.";
            Tick(0f);
        }

        public override void Tick(float dt)
        {
            if (App == null || App.AR == null) return;
            ARService ar = App.AR;
            if (ar.Mode == ArMode.Ar)
            {
                _statusLine.text = "AR status: " + (string.IsNullOrEmpty(ar.StateText) ? "Starting..." : ar.StateText);
                _statusLine.color = ar.TrackingLost || ar.SessionStarting ? UIKit.Orange : UIKit.Ink;
                _planesLine.text = "Horizontal surfaces detected: " + ar.PlaneCount + (ar.PlaneCount > 0 ? "" : "  (move the phone slowly over the floor)");
                bool low = ar.LowLight || ar.IsLightTooLow();
                _lightLine.text = low ? "Light: TOO DARK - move to a brighter place or turn on a light." : "Light: OK";
                _lightLine.color = low ? UIKit.Orange : UIKit.Dim;
                bool lost = ar.TrackingLost;
                _warningLine.text = (lost ? "Tracking is not ready. Point the phone at the floor and move slowly.\n" : "") +
                                    "AR surface detection does not find every wall, step, object or person. Check your space yourself.";
            }
            else
            {
                _statusLine.text = "Simulated mode: no AR device found. A virtual floor and field are used.";
                _statusLine.color = UIKit.Ink;
                _planesLine.text = "Virtual floor ready. Plenty of space.";
                _lightLine.text = "Light: simulated";
                _lightLine.color = UIKit.Dim;
                _warningLine.text = "In the real game, AR surface detection does not find every wall, step, object or person. Check your space yourself.";
            }
        }
    }
}
