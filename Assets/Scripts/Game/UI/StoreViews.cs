using System.Collections.Generic;
using Offgrid.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Offgrid.Game
{
    // ============================================================================================ ARMORY (loadout)

    public sealed class ArmoryView : UiView
    {
        private Text _coinsText;
        private Text _primaryText;
        private Text _secondaryText;
        private RectTransform _grid;
        private RectTransform _details;
        private int _page;
        private string _selectedWeaponId = "";
        private bool _primaryTarget = true;
        private const int PageSize = 6;

        public void Build(GameApp app, UIRoot ui, Transform layer)
        {
            App = app;
            UI = ui;
            Root = ViewKit.CreateRoot(layer, "Armory");
            RectTransform root = Root;
            ViewKit.TopBar(root, "ARMORY", "Loadout: choose your primary and secondary weapon from the weapons you own.", ui, delegate
            {
                app.PlayUiSound(SoundId.UiBack, 0.6f);
                ui.ShowMainMenu();
            }, out _coinsText);

            Image slotBar = UIKit.Panel(root, "SlotBar", new Color(0.063f, 0.09f, 0.13f, 0.95f), 18, UIKit.Line, 2);
            UIKit.TopLeft(ViewKit.RectOf(slotBar), 50f, 150f, 1820f, 96f);
            _primaryText = UIKit.Label(slotBar.transform, "Primary", "", 28, UIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.LeftCenter(ViewKit.RectOf(_primaryText), 28f, 0f, 900f, 40f);
            _secondaryText = UIKit.Label(slotBar.transform, "Secondary", "", 28, UIKit.Dim, TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.RightCenter(ViewKit.RectOf(_secondaryText), 28f, 0f, 860f, 40f);

            Button prev = UIKit.Button(root, "Prev", "< PREV", UIKit.Panel2, UIKit.Ink, delegate { ChangePage(-1); }, 26, UIKit.Line);
            UIKit.TopLeft(ViewKit.RectOf(prev), 50f, 268f, 180f, 64f);
            Button next = UIKit.Button(root, "Next", "NEXT >", UIKit.Panel2, UIKit.Ink, delegate { ChangePage(1); }, 26, UIKit.Line);
            UIKit.TopLeft(ViewKit.RectOf(next), 1690f, 268f, 180f, 64f);

            _grid = UIKit.Node(root, "Grid");
            UIKit.TopLeft(_grid, 50f, 268f, 1820f, 300f);

            _details = UIKit.Node(root, "Details");
            UIKit.TopLeft(_details, 50f, 596f, 1820f, 420f);
        }

        private void ChangePage(int delta)
        {
            int count = App.Save.Inventory.OwnedWeapons.Count;
            int pages = Mathf.Max(1, (count + PageSize - 1) / PageSize);
            _page = (_page + delta + pages) % pages;
            App.PlayUiSound(SoundId.UiClick, 0.5f);
            Refresh();
        }

        private void SelectWeapon(string id, bool primary)
        {
            _selectedWeaponId = id;
            _primaryTarget = primary;
            App.PlayUiSound(SoundId.UiClick, 0.5f);
            Refresh();
        }

        private void Assign(string weaponId, bool primary)
        {
            OperationResult r = MarketplaceService.EquipWeapon(App.Save, primary, weaponId, App.Catalog);
            if (r.Success)
            {
                App.RefreshLoadout();
                App.SaveNow();
                App.NotifySaveChanged();
                App.PlayUiSound(SoundId.UiConfirm, 0.6f);
                UI.Toast("Equipped as " + (primary ? "primary" : "secondary") + " weapon.");
            }
            else
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast(r.Message);
            }
            Refresh();
        }

        public override void Refresh()
        {
            ViewKit.RefreshCoins(_coinsText, App);
            _primaryText.text = "PRIMARY:  " + (App.PrimaryWeaponDef != null ? App.PrimaryWeaponDef.DisplayName : "(none - using secondary only)");
            _secondaryText.text = "SECONDARY:  " + (App.SecondaryWeaponDef != null ? App.SecondaryWeaponDef.DisplayName : "(none)");

            List<string> owned = App.Save.Inventory.OwnedWeapons;
            int pages = Mathf.Max(1, (owned.Count + PageSize - 1) / PageSize);
            if (_page >= pages) _page = pages - 1;
            if (_page < 0) _page = 0;

            UIKit.Clear(_grid);
            int start = _page * PageSize;
            for (int i = 0; i < PageSize && start + i < owned.Count; i++)
            {
                WeaponDef def = App.Catalog.FindWeapon(owned[start + i]);
                if (def == null) continue;
                int col = i % 3;
                int row = i / 3;
                BuildCard(def, 20f + col * 600f, 8f + row * 146f);
            }
            BuildDetails();
        }

        private void BuildCard(WeaponDef def, float x, float y)
        {
            bool selected = def.Id == _selectedWeaponId;
            Color rarity = UIKit.RarityColor(def.Rarity);
            Image card = UIKit.Panel(_grid, "Card_" + def.Id, selected ? UIKit.BlueDark : UIKit.Panel2, 16, selected ? UIKit.Orange : UIKit.Line, selected ? 3 : 2);
            UIKit.TopLeft(ViewKit.RectOf(card), x, y, 580f, 132f);

            RectTransform accent = UIKit.Node(card.transform, "Accent");
            UIKit.LeftCenter(accent, 12f, 0f, 8f, 100f);
            Image accImg = accent.gameObject.AddComponent<Image>();
            accImg.sprite = UIKit.BoxSprite(rarity, 4);
            accImg.raycastTarget = false;

            Button hit = UIKit.Button(card.transform, "Select", "", UIKit.Surface, UIKit.Ink, delegate { SelectWeapon(def.Id, _primaryTarget); }, 20);
            UiButtonRef hitRef = UIKit.Ref(hit);
            if (hitRef != null && hitRef.Background != null) { hitRef.Background.color = new Color(1f, 1f, 1f, 0f); }
            UIKit.Stretch(ViewKit.RectOf(hit), 0f, 0f, 0f, 0f);

            Text name = UIKit.Label(card.transform, "Name", def.DisplayName, 28, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(name), 32f, 12f, 340f, 36f);
            Text rarityText = UIKit.Label(card.transform, "Rarity", def.Rarity.ToString().ToUpperInvariant(), 20, rarity, TextAnchor.UpperRight, FontStyle.Bold);
            UIKit.TopRight(ViewKit.RectOf(rarityText), 16f, 16f, 200f, 28f);
            Text stats = UIKit.Label(card.transform, "Stats", UIKit.CategoryName(def.Category) + "  |  DMG " + def.Damage.ToString("0") + "  |  RATE " + def.FireRate.ToString("0.0") + "/s  |  MAG " + def.MagazineSize, 21, UIKit.Dim, TextAnchor.UpperLeft);
            UIKit.TopLeft(ViewKit.RectOf(stats), 32f, 52f, 530f, 30f);

            bool isPrimary = App.Save.Loadout.PrimaryWeaponId == def.Id;
            bool isSecondary = App.Save.Loadout.SecondaryWeaponId == def.Id;
            Button p = UIKit.Button(card.transform, "SetPrimary", isPrimary ? "PRIMARY" : "SET PRIMARY", isPrimary ? UIKit.Blue : UIKit.Panel3, isPrimary ? Color.white : UIKit.Ink, delegate { Assign(def.Id, true); }, 21, isPrimary ? UIKit.Blue : UIKit.Line);
            UIKit.BottomLeft(ViewKit.RectOf(p), 32f, 12f, 250f, 52f);
            Button s = UIKit.Button(card.transform, "SetSecondary", isSecondary ? "SECONDARY" : "SET SECONDARY", isSecondary ? UIKit.Blue : UIKit.Panel3, isSecondary ? Color.white : UIKit.Ink, delegate { Assign(def.Id, false); }, 21, isSecondary ? UIKit.Blue : UIKit.Line);
            UIKit.BottomLeft(ViewKit.RectOf(s), 296f, 12f, 266f, 52f);
        }

        private void BuildDetails()
        {
            UIKit.Clear(_details);
            WeaponDef def = App.Catalog.FindWeapon(_selectedWeaponId);
            Image panel = UIKit.Panel(_details, "Panel", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.Stretch(ViewKit.RectOf(panel), 0f, 0f, 0f, 0f);
            if (def == null)
            {
                Text hint = UIKit.Label(panel.transform, "Hint", "Select a weapon card to see its full statistics and description.", 26, UIKit.Dim, TextAnchor.MiddleCenter);
                UIKit.Stretch(ViewKit.RectOf(hint), 30f, 30f, 20f, 20f);
                return;
            }
            Color rarity = UIKit.RarityColor(def.Rarity);
            Text name = UIKit.Label(panel.transform, "Name", def.DisplayName, 40, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(name), 30f, 20f, 800f, 50f);
            Text rarityText = UIKit.Label(panel.transform, "Rarity", def.Rarity.ToString().ToUpperInvariant() + "  |  " + UIKit.CategoryName(def.Category), 24, rarity, TextAnchor.UpperRight, FontStyle.Bold);
            UIKit.TopRight(ViewKit.RectOf(rarityText), 30f, 30f, 700f, 34f);
            Text desc = UIKit.Label(panel.transform, "Desc", def.Description, 25, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(desc), 30f, 78f, 1740f, 64f);

            float dps = def.DamagePerSecond;
            string[] cols =
            {
                "Damage: " + def.Damage.ToString("0.#") + (def.Pellets > 1 ? " x " + def.Pellets + " pellets" : ""),
                "Fire rate: " + def.FireRate.ToString("0.0") + " shots/s " + (def.Automatic ? "(auto)" : "(semi)"),
                "Damage per second: " + dps.ToString("0"),
                "Magazine: " + def.MagazineSize + "   Reserve: " + def.ReserveAmmo,
                "Reload time: " + def.ReloadTime.ToString("0.0") + " s",
                "Range: " + def.Range.ToString("0") + " m (falloff from " + def.FalloffStart.ToString("0") + " m)",
                "Spread: " + def.SpreadDegrees.ToString("0.0") + " deg   Recoil: " + def.RecoilKick.ToString("0.0"),
                "Aim sensitivity scale: " + def.AimSensitivityScale.ToString("0.00")
            };
            for (int i = 0; i < cols.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                Text line = UIKit.Label(panel.transform, "Stat" + i, cols[i], 25, UIKit.Ink, TextAnchor.MiddleLeft);
                UIKit.TopLeft(ViewKit.RectOf(line), 30f + col * 890f, 160f + row * 44f, 860f, 40f);
            }
            Button assign = UIKit.Button(panel.transform, "Assign", "EQUIP AS " + (_primaryTarget ? "PRIMARY" : "SECONDARY") + " WEAPON", UIKit.Blue, Color.white, delegate { Assign(def.Id, _primaryTarget); }, 28);
            UIKit.BottomRight(ViewKit.RectOf(assign), 30f, 24f, 560f, 76f);
            Text tip = UIKit.Label(panel.transform, "Tip", "Weapons are permanent once owned. Find more in the Marketplace and in reward cases.", 22, UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.BottomLeft(ViewKit.RectOf(tip), 30f, 40f, 1100f, 34f);
        }
    }

    // ============================================================================================ MARKETPLACE

    public sealed class MarketplaceView : UiView
    {
        private Text _coinsText;
        private int _category; // 0 = all, 1..5 = weapon categories, 6 = equipment
        private int _page;
        private RectTransform _grid;
        private RectTransform _confirm;
        private Text _confirmText;
        private string _pendingKind = "";
        private string _pendingId = "";
        private int _pendingCost;
        private readonly List<WeaponDef> _list = new List<WeaponDef>();
        private const int PageSize = 4;
        private static readonly string[] Tabs = { "ALL", "PISTOLS", "ASSAULT", "SHOTGUNS", "SNIPERS", "HEAVY", "EQUIPMENT" };

        public void Build(GameApp app, UIRoot ui, Transform layer)
        {
            App = app;
            UI = ui;
            Root = ViewKit.CreateRoot(layer, "Marketplace");
            RectTransform root = Root;
            ViewKit.TopBar(root, "MARKETPLACE", "Spend OFFGRID COINS on permanent weapons and equipment restocks. No real money.", ui, delegate
            {
                app.PlayUiSound(SoundId.UiBack, 0.6f);
                ui.ShowMainMenu();
            }, out _coinsText);

            float tabWidth = 252f;
            for (int i = 0; i < Tabs.Length; i++)
            {
                int tab = i;
                Button b = UIKit.Button(root, "Tab" + i, Tabs[i], UIKit.Panel2, UIKit.Dim, delegate
                {
                    _category = tab;
                    _page = 0;
                    app.PlayUiSound(SoundId.UiClick, 0.5f);
                    Refresh();
                }, 24, UIKit.Line);
                UIKit.TopLeft(ViewKit.RectOf(b), 48f + i * (tabWidth + 8f), 150f, tabWidth, 62f);
                _categoryTabs.Add(b);
            }
            Button prev = UIKit.Button(root, "Prev", "<", UIKit.Panel2, UIKit.Ink, delegate { ChangePage(-1); }, 30, UIKit.Line);
            UIKit.TopRight(ViewKit.RectOf(prev), 148f, 150f, 96f, 62f);
            Button next = UIKit.Button(root, "Next", ">", UIKit.Panel2, UIKit.Ink, delegate { ChangePage(1); }, 30, UIKit.Line);
            UIKit.TopRight(ViewKit.RectOf(next), 44f, 150f, 96f, 62f);

            _grid = UIKit.Node(root, "Grid");
            UIKit.TopLeft(_grid, 48f, 230f, 1824f, 760f);

            // Purchase confirmation overlay
            _confirm = UIKit.Node(root, "Confirm");
            UIKit.Stretch(_confirm, 0f, 0f, 0f, 0f);
            Image dim = UIKit.Box(_confirm, "Dim", ProceduralTextures.RoundedRect(48, 4, Color.white, Color.white, 0), new Color(0f, 0f, 0f, 0.78f), true);
            UIKit.Stretch(ViewKit.RectOf(dim), 0f, 0f, 0f, 0f);
            Image box = UIKit.Panel(_confirm, "Box", new Color(0.08f, 0.1f, 0.14f, 0.99f), 22, UIKit.Blue, 2);
            UIKit.Center(ViewKit.RectOf(box), 0f, 0f, 900f, 400f);
            Text q = UIKit.Label(box.transform, "Title", "CONFIRM PURCHASE", 40, UIKit.Ink, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.TopCenter(ViewKit.RectOf(q), 0f, 34f, 820f, 52f);
            _confirmText = UIKit.Label(box.transform, "Body", "", 28, UIKit.Dim, TextAnchor.UpperCenter, FontStyle.Normal, true);
            UIKit.TopCenter(ViewKit.RectOf(_confirmText), 0f, 104f, 800f, 150f);
            Button yes = UIKit.Button(box.transform, "Yes", "BUY", UIKit.Orange, Color.white, ConfirmPurchase, 32, new Color(1f, 0.75f, 0.4f, 1f));
            UIKit.BottomRight(ViewKit.RectOf(yes), 420f, 30f, 380f, 84f);
            Button no = UIKit.Button(box.transform, "No", "CANCEL", UIKit.Panel2, UIKit.Ink, delegate
            {
                app.PlayUiSound(SoundId.UiBack, 0.5f);
                _confirm.gameObject.SetActive(false);
            }, 30, UIKit.Line);
            UIKit.BottomLeft(ViewKit.RectOf(no), 30f, 30f, 380f, 84f);
            _confirm.gameObject.SetActive(false);
        }

        private void ChangePage(int delta)
        {
            int pages = Mathf.Max(1, (_list.Count + PageSize - 1) / PageSize);
            _page = (_page + delta + pages) % pages;
            App.PlayUiSound(SoundId.UiClick, 0.5f);
            Refresh();
        }

        private void RebuildList()
        {
            _list.Clear();
            if (_category == 6) return;
            for (int i = 0; i < App.Catalog.Weapons.Count; i++)
            {
                WeaponDef def = App.Catalog.Weapons[i];
                bool match = _category == 0;
                if (!match)
                {
                    WeaponCategory wanted = _category == 1 ? WeaponCategory.Pistol : _category == 2 ? WeaponCategory.AssaultRifle : _category == 3 ? WeaponCategory.Shotgun : _category == 4 ? WeaponCategory.Sniper : WeaponCategory.Heavy;
                    match = def.Category == wanted;
                }
                if (match) _list.Add(def);
            }
        }

        public override void Show()
        {
            RebuildList();
            base.Show();
        }

        public override void Refresh()
        {
            ViewKit.RefreshCoins(_coinsText, App);
            if (_category != 6) RebuildList();

            // Tab highlight
            for (int i = 0; i < Tabs.Length; i++)
            {
                Button tb = i < _categoryTabs.Count ? _categoryTabs[i] : null;
                if (tb == null) continue;
                UiButtonRef reff = UIKit.Ref(tb);
                if (reff == null) continue;
                bool active = i == _category;
                reff.FillColor = active ? UIKit.Blue : UIKit.Panel2;
                reff.Background.sprite = active ? UIKit.BoxSpriteBordered(UIKit.Blue, UIKit.Blue, 14, 2) : UIKit.BoxSpriteBordered(UIKit.Panel2, UIKit.Line, 14, 2);
                reff.Label.color = active ? Color.white : UIKit.Dim;
            }

            UIKit.Clear(_grid);
            if (_category == 6)
            {
                BuildEquipmentCards();
                return;
            }

            int pages = Mathf.Max(1, (_list.Count + PageSize - 1) / PageSize);
            if (_page >= pages) _page = pages - 1;
            if (_page < 0) _page = 0;
            int start = _page * PageSize;
            for (int i = 0; i < PageSize && start + i < _list.Count; i++)
            {
                int col = i % 2;
                int row = i / 2;
                BuildWeaponCard(_list[start + i], 6f + col * 912f, 6f + row * 376f);
            }
            Text pageText = UIKit.Label(_grid, "Page", "PAGE " + (_page + 1) + " / " + pages, 22, UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.TopRight(ViewKit.RectOf(pageText), 270f, -38f, 300f, 30f);
        }

        private readonly List<Button> _categoryTabs = new List<Button>();

        private void BuildWeaponCard(WeaponDef def, float x, float y)
        {
            bool owned = MarketplaceService.IsOwned(App.Save, def.Id);
            int level = ProgressionService.GetLevel(App.Save, App.Catalog);
            bool levelLocked = !owned && level < def.UnlockLevel;
            bool canAfford = App.Save.Wallet.Coins >= def.Price;
            Color rarity = UIKit.RarityColor(def.Rarity);

            Image card = UIKit.Panel(_grid, "W_" + def.Id, UIKit.Panel2, 20, owned ? UIKit.Green : UIKit.Line, 2);
            UIKit.TopLeft(ViewKit.RectOf(card), x, y, 900f, 360f);

            // Preview panel (stylised procedural card art)
            Image preview = UIKit.Panel(card.transform, "Preview", new Color(0.04f, 0.06f, 0.09f, 1f), 16, rarity, 2);
            UIKit.TopLeft(ViewKit.RectOf(preview), 18f, 18f, 280f, 210f);
            Text glyph = UIKit.Label(preview.transform, "Glyph", def.Category == WeaponCategory.Pistol ? "P" : def.Category == WeaponCategory.AssaultRifle ? "AR" : def.Category == WeaponCategory.Shotgun ? "SG" : def.Category == WeaponCategory.Sniper ? "SR" : "HV", 96, new Color(rarity.r, rarity.g, rarity.b, 0.9f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Center(ViewKit.RectOf(glyph), 0f, 16f, 250f, 110f);
            Text cat = UIKit.Label(preview.transform, "Cat", UIKit.CategoryName(def.Category), 20, UIKit.Dim, TextAnchor.LowerCenter, FontStyle.Bold);
            UIKit.BottomCenter(ViewKit.RectOf(cat), 0f, 12f, 250f, 28f);
            Image bar = UIKit.Box(card.transform, "Bar", UIKit.BoxSprite(rarity, 4), Color.white);
            UIKit.TopLeft(ViewKit.RectOf(bar), 316f, 26f, 6f, 60f);
            bar.raycastTarget = false;

            Text name = UIKit.Label(card.transform, "Name", def.DisplayName, 36, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(name), 336f, 20f, 540f, 46f);
            Text rarityText = UIKit.Label(card.transform, "Rarity", def.Rarity.ToString().ToUpperInvariant() + "  |  " + UIKit.CategoryName(def.Category), 22, rarity, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(rarityText), 338f, 68f, 540f, 30f);
            Text desc = UIKit.Label(card.transform, "Desc", def.Description, 21, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.TopLeft(ViewKit.RectOf(desc), 338f, 102f, 540f, 60f);

            string stats = "DMG " + def.Damage.ToString("0.#") + (def.Pellets > 1 ? "x" + def.Pellets : "") + "   RATE " + def.FireRate.ToString("0.0") + "/s   MAG " + def.MagazineSize + "\nDPS " + def.DamagePerSecond.ToString("0") + "   RANGE " + def.Range.ToString("0") + "m   RELOAD " + def.ReloadTime.ToString("0.0") + "s";
            Text statsText = UIKit.Label(card.transform, "Stats", stats, 21, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UIKit.BottomLeft(ViewKit.RectOf(statsText), 20f, 20f, 500f, 70f);

            string state;
            string actionLabel;
            Color actionFill;
            Color actionText;
            if (owned)
            {
                state = "OWNED";
                actionLabel = App.Save.Loadout.PrimaryWeaponId == def.Id ? "EQUIPPED: PRIMARY" : (App.Save.Loadout.SecondaryWeaponId == def.Id ? "EQUIPPED: SECONDARY" : "EQUIP PRIMARY");
                actionFill = UIKit.Blue;
                actionText = Color.white;
            }
            else if (levelLocked)
            {
                state = "LOCKED - REACH LEVEL " + def.UnlockLevel;
                actionLabel = "LOCKED  (LEVEL " + def.UnlockLevel + ")";
                actionFill = UIKit.Panel3;
                actionText = UIKit.Muted;
            }
            else if (!canAfford)
            {
                state = "PRICE " + UIKit.Coins(def.Price) + " COINS  -  NEED " + UIKit.Coins(def.Price - App.Save.Wallet.Coins) + " MORE";
                actionLabel = "NOT ENOUGH COINS";
                actionFill = UIKit.Panel3;
                actionText = UIKit.Orange;
            }
            else
            {
                state = def.Price == 0 ? "FREE" : "PRICE " + UIKit.Coins(def.Price) + " COINS";
                actionLabel = def.Price == 0 ? "UNLOCK FREE" : "BUY  " + UIKit.Coins(def.Price);
                actionFill = UIKit.Orange;
                actionText = Color.white;
            }
            Text stateText = UIKit.Label(card.transform, "State", state, 22, owned ? UIKit.Green : (levelLocked ? UIKit.Muted : (canAfford ? UIKit.Gold : UIKit.Orange)), TextAnchor.UpperRight, FontStyle.Bold);
            UIKit.TopRight(ViewKit.RectOf(stateText), 22f, 24f, 330f, 30f);

            WeaponDef captured = def;
            Button action = UIKit.Button(card.transform, "Action", actionLabel, actionFill, actionText, delegate { OnActionPressed(captured); }, 27, owned ? UIKit.Blue : (canAfford && !levelLocked ? new Color(1f, 0.75f, 0.4f, 1f) : UIKit.Line));
            UIKit.TopRight(ViewKit.RectOf(action), 20f, 118f, 330f, 84f);
        }

        private void OnActionPressed(WeaponDef def)
        {
            if (MarketplaceService.IsOwned(App.Save, def.Id))
            {
                OperationResult r = MarketplaceService.EquipWeapon(App.Save, true, def.Id, App.Catalog);
                if (r.Success)
                {
                    App.RefreshLoadout();
                    App.SaveNow();
                    App.NotifySaveChanged();
                    App.PlayUiSound(SoundId.UiConfirm, 0.6f);
                    UI.Toast(def.DisplayName + " equipped as primary.");
                }
                Refresh();
                return;
            }
            int level = ProgressionService.GetLevel(App.Save, App.Catalog);
            if (level < def.UnlockLevel)
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast("Locked: reach level " + def.UnlockLevel + " to unlock " + def.DisplayName + ".");
                return;
            }
            if (App.Save.Wallet.Coins < def.Price)
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast("Not enough OFFGRID COINS. You need " + UIKit.Coins(def.Price - App.Save.Wallet.Coins) + " more.");
                return;
            }
            OpenConfirm("weapon", def.Id, def.Price, "Buy " + def.DisplayName + " for " + UIKit.Coins(def.Price) + " OFFGRID COINS?\n\nYour balance after purchase: " + UIKit.Coins(App.Save.Wallet.Coins - def.Price) + " coins.\nWeapons are permanent once bought.");
        }

        private void BuildEquipmentCards()
        {
            for (int i = 0; i < App.Catalog.Equipment.Count; i++)
            {
                EquipmentDef def = App.Catalog.Equipment[i];
                int col = i % 2;
                int row = i / 2;
                Image card = UIKit.Panel(_grid, "E_" + def.Id, UIKit.Panel2, 20, UIKit.Line, 2);
                UIKit.TopLeft(ViewKit.RectOf(card), 6f + col * 912f, 6f + row * 250f, 900f, 238f);
                Text glyph = UIKit.Label(card.transform, "Glyph", def.IconGlyph, 46, UIKit.Blue, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.TopLeft(ViewKit.RectOf(glyph), 20f, 20f, 96f, 66f);
                Text name = UIKit.Label(card.transform, "Name", def.DisplayName, 30, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
                UIKit.TopLeft(ViewKit.RectOf(name), 130f, 20f, 480f, 40f);
                int count = MarketplaceService.GetEquipmentCount(App.Save, def.Id);
                Text countText = UIKit.Label(card.transform, "Count", "OWNED " + count + " / " + def.MaxCount, 22, count >= def.MaxCount ? UIKit.Orange : UIKit.Dim, TextAnchor.UpperRight, FontStyle.Bold);
                UIKit.TopRight(ViewKit.RectOf(countText), 22f, 26f, 260f, 30f);
                Text desc = UIKit.Label(card.transform, "Desc", def.Description, 21, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
                UIKit.TopLeft(ViewKit.RectOf(desc), 130f, 64f, 740f, 58f);
                Text meta = UIKit.Label(card.transform, "Meta", "Price: " + def.Price + " coins per charge  |  Cooldown " + def.Cooldown.ToString("0") + "s  |  Unlock level " + def.UnlockLevel, 20, UIKit.Muted, TextAnchor.LowerLeft);
                UIKit.BottomLeft(ViewKit.RectOf(meta), 22f, 22f, 560f, 28f);
                EquipmentDef captured = def;
                Button buy = UIKit.Button(card.transform, "Buy", "RESTOCK 1  (" + def.Price + ")", UIKit.Orange, Color.white, delegate { OnEquipmentPressed(captured); }, 25, new Color(1f, 0.75f, 0.4f, 1f));
                UIKit.BottomRight(ViewKit.RectOf(buy), 20f, 16f, 300f, 66f);
                if (count >= def.MaxCount) UIKit.SetButton(buy, "STORAGE FULL", false, UIKit.Panel3);
            }
        }

        private void OnEquipmentPressed(EquipmentDef def)
        {
            int count = MarketplaceService.GetEquipmentCount(App.Save, def.Id);
            if (count >= def.MaxCount)
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast("Storage is full for " + def.DisplayName + " (" + def.MaxCount + ").");
                return;
            }
            int level = ProgressionService.GetLevel(App.Save, App.Catalog);
            if (level < def.UnlockLevel)
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast("Locked: reach level " + def.UnlockLevel + " to restock " + def.DisplayName + ".");
                return;
            }
            if (App.Save.Wallet.Coins < def.Price)
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast("Not enough OFFGRID COINS. You need " + UIKit.Coins(def.Price - App.Save.Wallet.Coins) + " more.");
                return;
            }
            OpenConfirm("equipment", def.Id, def.Price, "Restock 1 " + def.DisplayName + " for " + def.Price + " OFFGRID COINS?\n\nYour balance after purchase: " + UIKit.Coins(App.Save.Wallet.Coins - def.Price) + " coins.");
        }

        private void OpenConfirm(string kind, string id, int cost, string text)
        {
            _pendingKind = kind;
            _pendingId = id;
            _pendingCost = cost;
            _confirmText.text = text;
            _confirm.gameObject.SetActive(true);
            App.PlayUiSound(SoundId.UiClick, 0.5f);
        }

        private void ConfirmPurchase()
        {
            _confirm.gameObject.SetActive(false);
            if (_pendingKind == "weapon")
            {
                WeaponDef def = App.Catalog.FindWeapon(_pendingId);
                OperationResult r = MarketplaceService.PurchaseWeapon(App.Save, _pendingId, App.Catalog, App.NowUnix);
                if (r.Success)
                {
                    App.RefreshLoadout();
                    App.SaveNow();
                    App.NotifySaveChanged();
                    App.PlayUiSound(SoundId.Purchase, 0.9f);
                    if (App.Save.Settings.HapticsEnabled) Handheld.Vibrate();
                    UI.Flash("PURCHASE COMPLETE", UIKit.Green, 1.6f);
                    UI.Toast((def != null ? def.DisplayName : "Weapon") + " unlocked permanently.");
                }
                else
                {
                    App.PlayUiSound(SoundId.Error, 0.6f);
                    UI.Toast(r.Message);
                }
            }
            else if (_pendingKind == "equipment")
            {
                OperationResult r = MarketplaceService.PurchaseEquipment(App.Save, _pendingId, 1, App.Catalog, App.NowUnix);
                if (r.Success)
                {
                    App.SaveNow();
                    App.NotifySaveChanged();
                    App.PlayUiSound(SoundId.Purchase, 0.9f);
                    if (App.Save.Settings.HapticsEnabled) Handheld.Vibrate();
                    UI.Flash("RESTOCKED", UIKit.Green, 1.4f);
                    UI.Toast(r.Message);
                }
                else
                {
                    App.PlayUiSound(SoundId.Error, 0.6f);
                    UI.Toast(r.Message);
                }
            }
            _pendingKind = "";
            _pendingId = "";
            Refresh();
        }
    }

    // ============================================================================================ INVENTORY

    public sealed class InventoryView : UiView
    {
        private Text _coinsText;
        private RectTransform _grid;
        private Text _summary;
        private RectTransform _confirm;
        private Text _confirmText;
        private string _confirmKind = "";
        private int _confirmSlot = -1;
        private string _confirmId = "";

        public void Build(GameApp app, UIRoot ui, Transform layer)
        {
            App = app;
            UI = ui;
            Root = ViewKit.CreateRoot(layer, "Inventory");
            RectTransform root = Root;
            ViewKit.TopBar(root, "INVENTORY", "Equipment charges and loadout slots. Equipment is consumed when you use it in a match.", ui, delegate
            {
                app.PlayUiSound(SoundId.UiBack, 0.6f);
                ui.ShowMainMenu();
            }, out _coinsText);

            Image summaryBar = UIKit.Panel(root, "SummaryBar", new Color(0.063f, 0.09f, 0.13f, 0.95f), 18, UIKit.Line, 2);
            UIKit.TopLeft(ViewKit.RectOf(summaryBar), 40f, 150f, 1840f, 84f);
            _summary = UIKit.Label(summaryBar.transform, "Summary", "", 24, UIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Stretch(ViewKit.RectOf(_summary), 24f, 24f, 6f, 6f);

            _grid = UIKit.Node(root, "Grid");
            UIKit.TopLeft(_grid, 40f, 252f, 1840f, 720f);

            Image weaponBar = UIKit.Panel(root, "WeaponBar", new Color(0.063f, 0.09f, 0.13f, 0.95f), 18, UIKit.Line, 2);
            UIKit.BottomLeft(ViewKit.RectOf(weaponBar), 40f, 30f, 1840f, 84f);
            Text wText = UIKit.Label(weaponBar.transform, "Weapons", "", 24, UIKit.Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
            wText.name = "WeaponText";
            UIKit.Stretch(ViewKit.RectOf(wText), 24f, 24f, 6f, 6f);
            _weaponSummary = wText;

            _confirm = UIKit.Node(root, "Confirm");
            UIKit.Stretch(_confirm, 0f, 0f, 0f, 0f);
            Image dim = UIKit.Box(_confirm, "Dim", ProceduralTextures.RoundedRect(48, 4, Color.white, Color.white, 0), new Color(0f, 0f, 0f, 0.78f), true);
            UIKit.Stretch(ViewKit.RectOf(dim), 0f, 0f, 0f, 0f);
            Image box = UIKit.Panel(_confirm, "Box", new Color(0.08f, 0.1f, 0.14f, 0.99f), 22, UIKit.Orange, 2);
            UIKit.Center(ViewKit.RectOf(box), 0f, 0f, 900f, 380f);
            Text q = UIKit.Label(box.transform, "Title", "CONFIRM RESTOCK", 40, UIKit.Ink, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.TopCenter(ViewKit.RectOf(q), 0f, 32f, 820f, 52f);
            _confirmText = UIKit.Label(box.transform, "Body", "", 28, UIKit.Dim, TextAnchor.UpperCenter, FontStyle.Normal, true);
            UIKit.TopCenter(ViewKit.RectOf(_confirmText), 0f, 100f, 800f, 140f);
            Button yes = UIKit.Button(box.transform, "Yes", "CONFIRM", UIKit.Orange, Color.white, Confirm, 30, new Color(1f, 0.75f, 0.4f, 1f));
            UIKit.BottomRight(ViewKit.RectOf(yes), 420f, 28f, 380f, 84f);
            Button no = UIKit.Button(box.transform, "No", "CANCEL", UIKit.Panel2, UIKit.Ink, delegate
            {
                app.PlayUiSound(SoundId.UiBack, 0.5f);
                _confirm.gameObject.SetActive(false);
            }, 30, UIKit.Line);
            UIKit.BottomLeft(ViewKit.RectOf(no), 30f, 28f, 380f, 84f);
            _confirm.gameObject.SetActive(false);
        }

        private Text _weaponSummary;

        public override void Refresh()
        {
            ViewKit.RefreshCoins(_coinsText, App);
            UIKit.Clear(_grid);
            string[] active = MarketplaceService.GetActiveEquipmentSlots(App.Save);
            string slotLine = "ACTIVE SLOTS:   ";
            for (int i = 0; i < 4; i++)
            {
                EquipmentDef ed = string.IsNullOrEmpty(active[i]) ? null : App.Catalog.FindEquipment(active[i]);
                slotLine += "[" + (i + 1) + "] " + (ed != null ? ed.DisplayName : "empty") + (i < 3 ? "    " : "");
            }
            _summary.text = slotLine;
            _weaponSummary.text = "WEAPONS:  PRIMARY: " + (App.PrimaryWeaponDef != null ? App.PrimaryWeaponDef.DisplayName : "(none)") + "    SECONDARY: " + (App.SecondaryWeaponDef != null ? App.SecondaryWeaponDef.DisplayName : "(none)") + "    -    Change weapons in the ARMORY.";

            for (int i = 0; i < App.Catalog.Equipment.Count; i++)
            {
                EquipmentDef def = App.Catalog.Equipment[i];
                int col = i % 3;
                int row = i / 3;
                float x = 6f + col * 614f;
                float y = 4f + row * 346f;
                int count = MarketplaceService.GetEquipmentCount(App.Save, def.Id);
                Image card = UIKit.Panel(_grid, "Item_" + def.Id, UIKit.Panel2, 18, UIKit.Line, 2);
                UIKit.TopLeft(ViewKit.RectOf(card), x, y, 602f, 334f);
                Text glyph = UIKit.Label(card.transform, "Glyph", def.IconGlyph, 40, UIKit.Blue, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIKit.TopLeft(ViewKit.RectOf(glyph), 20f, 16f, 80f, 54f);
                Text name = UIKit.Label(card.transform, "Name", def.DisplayName, 27, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
                UIKit.TopLeft(ViewKit.RectOf(name), 104f, 16f, 330f, 36f);
                Text countText = UIKit.Label(card.transform, "Count", "x" + count + " / " + def.MaxCount, 26, count > 0 ? UIKit.Gold : UIKit.Red, TextAnchor.UpperRight, FontStyle.Bold);
                UIKit.TopRight(ViewKit.RectOf(countText), 20f, 18f, 160f, 34f);
                Text desc = UIKit.Label(card.transform, "Desc", def.Description, 21, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
                UIKit.TopLeft(ViewKit.RectOf(desc), 20f, 74f, 562f, 62f);
                Text meta = UIKit.Label(card.transform, "Meta", "Cooldown " + def.Cooldown.ToString("0") + "s  |  Duration " + def.Duration.ToString("0.#") + "s  |  Radius " + def.Radius.ToString("0.#") + "m  |  Power " + def.Power.ToString("0"), 19, UIKit.Muted, TextAnchor.LowerLeft);
                UIKit.BottomLeft(ViewKit.RectOf(meta), 20f, 84f, 562f, 26f);

                // Slots
                for (int s = 0; s < 4; s++)
                {
                    int slot = s;
                    string slotId = active[s];
                    bool assigned = slotId == def.Id;
                    bool effective = assigned && count > 0;
                    Button slotBtn = UIKit.Button(card.transform, "Slot" + s, (slot + 1).ToString(), assigned ? (effective ? UIKit.Blue : UIKit.OrangeDark) : UIKit.Panel3, assigned ? Color.white : UIKit.Dim, delegate { OnSlotPressed(slot, def.Id); }, 22, assigned ? (effective ? UIKit.Blue : UIKit.Orange) : UIKit.Line);
                    UIKit.BottomLeft(ViewKit.RectOf(slotBtn), 20f + s * 74f, 16f, 64f, 56f);
                }
                EquipmentDef captured = def;
                int currentCount = count;
                Button restock = UIKit.Button(card.transform, "Restock", "RESTOCK (" + def.Price + ")", UIKit.BlueDark, UIKit.Ink, delegate { OnRestockPressed(captured); }, 23, UIKit.Blue);
                UIKit.BottomRight(ViewKit.RectOf(restock), 18f, 14f, 280f, 62f);
                if (currentCount >= def.MaxCount) UIKit.SetButton(restock, "FULL", false, UIKit.Panel3);
            }

            // Slot legend on panel
            Text legend = UIKit.Label(_grid, "SlotLegend", "SLOT BUTTONS:  1  2  3  4  -  press a number to put this item in that HUD slot. Press the highlighted number again to clear the slot. Slots marked in orange have no charges left.", 19, UIKit.Muted, TextAnchor.LowerLeft, FontStyle.Normal, true);
            UIKit.BottomLeft(ViewKit.RectOf(legend), 20f, 2f, 1780f, 28f);
        }

        private void OnSlotPressed(int slot, string equipmentId)
        {
            string[] active = MarketplaceService.GetActiveEquipmentSlots(App.Save);
            bool assigned = active[slot] == equipmentId;
            OperationResult r = MarketplaceService.EquipEquipment(App.Save, slot, assigned ? "" : equipmentId, App.Catalog);
            if (r.Success)
            {
                App.RefreshLoadout();
                App.SaveNow();
                App.NotifySaveChanged();
                App.PlayUiSound(SoundId.UiClick, 0.5f);
                UI.Toast(assigned ? "Slot " + (slot + 1) + " cleared." : "Slot " + (slot + 1) + " set.");
            }
            else
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast(r.Message);
            }
            Refresh();
        }

        private void OnRestockPressed(EquipmentDef def)
        {
            int count = MarketplaceService.GetEquipmentCount(App.Save, def.Id);
            if (count >= def.MaxCount)
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast("Storage is full for " + def.DisplayName + ".");
                return;
            }
            if (App.Save.Wallet.Coins < def.Price)
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast("Not enough OFFGRID COINS. You need " + UIKit.Coins(def.Price - App.Save.Wallet.Coins) + " more.");
                return;
            }
            _confirmKind = "restock";
            _confirmId = def.Id;
            _confirmText.text = "Restock 1 " + def.DisplayName + " for " + def.Price + " OFFGRID COINS?\n\nBalance after purchase: " + UIKit.Coins(App.Save.Wallet.Coins - def.Price) + " coins.";
            _confirm.gameObject.SetActive(true);
            App.PlayUiSound(SoundId.UiClick, 0.5f);
        }

        private void Confirm()
        {
            _confirm.gameObject.SetActive(false);
            if (_confirmKind != "restock") return;
            OperationResult r = MarketplaceService.PurchaseEquipment(App.Save, _confirmId, 1, App.Catalog, App.NowUnix);
            if (r.Success)
            {
                App.SaveNow();
                App.NotifySaveChanged();
                App.PlayUiSound(SoundId.Purchase, 0.85f);
                UI.Toast(r.Message);
            }
            else
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast(r.Message);
            }
            Refresh();
        }
    }

    // ============================================================================================ CASES

    public sealed class CasesView : UiView
    {
        private Text _coinsText;
        private RectTransform _caseRow;
        private RectTransform _oddsPanel;
        private RectTransform _historyPanel;
        private RectTransform _revealOverlay;
        private Text _revealTitle;
        private Text _revealBody;
        private Text _revealSpin;
        private Button _revealContinue;
        private string _selectedCaseId = GameDefaults.StandardCaseId;
        private int _historyPage;
        private int _revealPhase; // 0 hidden, 1 spinning, 2 revealed
        private float _revealTimer;
        private CaseOpenResult _pendingResult;
        private CaseDef _pendingDef;

        public void Build(GameApp app, UIRoot ui, Transform layer)
        {
            App = app;
            UI = ui;
            Root = ViewKit.CreateRoot(layer, "Cases");
            RectTransform root = Root;
            ViewKit.TopBar(root, "CASES", "Earn cases by playing. Every case gives exactly one outcome. Odds are shown before you open.", ui, delegate
            {
                if (_revealPhase != 0) return;
                app.PlayUiSound(SoundId.UiBack, 0.6f);
                ui.ShowMainMenu();
            }, out _coinsText);

            _caseRow = UIKit.Node(root, "CaseRow");
            UIKit.TopLeft(_caseRow, 48f, 150f, 1824f, 380f);
            _oddsPanel = UIKit.Node(root, "Odds");
            UIKit.TopLeft(_oddsPanel, 48f, 548f, 900f, 470f);
            _historyPanel = UIKit.Node(root, "History");
            UIKit.TopLeft(_historyPanel, 972f, 548f, 900f, 470f);

            // Reveal overlay
            _revealOverlay = UIKit.Node(root, "Reveal");
            UIKit.Stretch(_revealOverlay, 0f, 0f, 0f, 0f);
            Image dim = UIKit.Box(_revealOverlay, "Dim", ProceduralTextures.RoundedRect(48, 4, Color.white, Color.white, 0), new Color(0f, 0f, 0f, 0.82f), true);
            UIKit.Stretch(ViewKit.RectOf(dim), 0f, 0f, 0f, 0f);
            Image box = UIKit.Panel(_revealOverlay, "Box", new Color(0.07f, 0.095f, 0.14f, 0.99f), 24, UIKit.Gold, 3);
            UIKit.Center(ViewKit.RectOf(box), 0f, 0f, 1100f, 560f);
            _revealSpin = UIKit.Label(box.transform, "Spin", "OPENING...", 64, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Center(ViewKit.RectOf(_revealSpin), 0f, 30f, 1000f, 90f);
            _revealTitle = UIKit.Label(box.transform, "Title", "", 72, UIKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.TopCenter(ViewKit.RectOf(_revealTitle), 0f, 54f, 1000f, 100f);
            _revealBody = UIKit.Label(box.transform, "Body", "", 32, UIKit.Dim, TextAnchor.UpperCenter, FontStyle.Normal, true);
            UIKit.TopCenter(ViewKit.RectOf(_revealBody), 0f, 180f, 940f, 250f);
            _revealContinue = UIKit.Button(box.transform, "Continue", "CONTINUE", UIKit.Blue, Color.white, DismissReveal, 34);
            UIKit.BottomCenter(ViewKit.RectOf(_revealContinue), 0f, 36f, 420f, 88f);
            _revealOverlay.gameObject.SetActive(false);
        }

        public override void Show()
        {
            base.Show();
        }

        public override void Refresh()
        {
            ViewKit.RefreshCoins(_coinsText, App);
            if (_revealPhase != 0) return;

            UIKit.Clear(_caseRow);
            for (int i = 0; i < App.Catalog.Cases.Count; i++)
            {
                CaseDef def = App.Catalog.Cases[i];
                int count = CaseService.GetCaseCount(App.Save, def.Id);
                bool selected = def.Id == _selectedCaseId;
                Color rarity = UIKit.RarityColor(def.Rarity);
                Image card = UIKit.Panel(_caseRow, "Case_" + def.Id, selected ? UIKit.BlueDark : UIKit.Panel2, 20, selected ? UIKit.Orange : rarity, selected ? 3 : 2);
                UIKit.TopLeft(ViewKit.RectOf(card), 4f + i * 612f, 4f, 596f, 360f);
                Text name = UIKit.Label(card.transform, "Name", def.DisplayName.ToUpperInvariant(), 38, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
                UIKit.TopLeft(ViewKit.RectOf(name), 24f, 20f, 520f, 50f);
                Text rarityText = UIKit.Label(card.transform, "Rarity", def.Rarity + "  |  value " + def.ValueCoins + " coins", 22, rarity, TextAnchor.UpperLeft, FontStyle.Bold);
                UIKit.TopLeft(ViewKit.RectOf(rarityText), 26f, 74f, 520f, 30f);
                Text desc = UIKit.Label(card.transform, "Desc", def.Description, 22, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Normal, true);
                UIKit.TopLeft(ViewKit.RectOf(desc), 24f, 112f, 548f, 66f);
                Text owned = UIKit.Label(card.transform, "Owned", "YOU OWN: " + count, 30, count > 0 ? UIKit.Gold : UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIKit.BottomLeft(ViewKit.RectOf(owned), 24f, 96f, 300f, 40f);
                CaseDef captured = def;
                Button select = UIKit.Button(card.transform, "Select", selected ? "SELECTED" : "VIEW ODDS", selected ? UIKit.Blue : UIKit.Panel3, selected ? Color.white : UIKit.Ink, delegate
                {
                    _selectedCaseId = captured.Id;
                    App.PlayUiSound(SoundId.UiClick, 0.5f);
                    Refresh();
                }, 24, selected ? UIKit.Blue : UIKit.Line);
                UIKit.BottomLeft(ViewKit.RectOf(select), 24f, 22f, 240f, 66f);
                Button open = UIKit.Button(card.transform, "Open", count > 0 ? "OPEN CASE" : "NO CASES", count > 0 ? UIKit.Orange : UIKit.Panel3, count > 0 ? Color.white : UIKit.Muted, delegate { OpenCase(captured); }, 28, count > 0 ? new Color(1f, 0.75f, 0.4f, 1f) : UIKit.Line);
                UIKit.BottomRight(ViewKit.RectOf(open), 22f, 22f, 280f, 70f);
                if (count <= 0) open.interactable = false;
            }

            // Odds panel
            UIKit.Clear(_oddsPanel);
            CaseDef sel = App.Catalog.FindCase(_selectedCaseId);
            Image oddsBox = UIKit.Panel(_oddsPanel, "OddsBox", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.Stretch(ViewKit.RectOf(oddsBox), 0f, 0f, 0f, 0f);
            if (sel != null)
            {
                Text head = UIKit.Label(oddsBox.transform, "Head", sel.DisplayName.ToUpperInvariant() + " - REWARD ODDS", 28, UIKit.Gold, TextAnchor.UpperLeft, FontStyle.Bold);
                UIKit.TopLeft(ViewKit.RectOf(head), 26f, 20f, 840f, 36f);
                List<CaseOddsEntry> odds = CaseService.GetOdds(sel, App.Catalog);
                float y = 70f;
                for (int i = 0; i < odds.Count; i++)
                {
                    CaseOddsEntry o = odds[i];
                    Color c = o.Outcome == CaseOutcomeType.Nothing ? UIKit.Muted : (o.Outcome == CaseOutcomeType.Xp ? UIKit.Blue : (o.Outcome == CaseOutcomeType.Coins ? UIKit.Gold : (o.Outcome == CaseOutcomeType.WeaponUnlock ? UIKit.Green : UIKit.Purple)));
                    Text label = UIKit.Label(oddsBox.transform, "L" + i, o.Label, 25, c, TextAnchor.MiddleLeft, FontStyle.Bold);
                    UIKit.TopLeft(ViewKit.RectOf(label), 26f, y, 260f, 34f);
                    Text prob = UIKit.Label(oddsBox.transform, "P" + i, (o.Probability * 100f).ToString("0.#") + "%", 26, UIKit.Ink, TextAnchor.MiddleRight, FontStyle.Bold);
                    UIKit.TopLeft(ViewKit.RectOf(prob), 290f, y, 120f, 34f);
                    Image barBg = UIKit.Box(oddsBox.transform, "B" + i, UIKit.BoxSprite(UIKit.Panel3, 8), Color.white);
                    UIKit.TopLeft(ViewKit.RectOf(barBg), 424f, y + 8f, 190f, 18f);
                    Image barFill = UIKit.Box(barBg.transform, "F", UIKit.BoxSprite(c, 8), Color.white);
                    UIKit.Stretch(ViewKit.RectOf(barFill), 2f, 2f, 2f, 2f);
                    ViewKit.RectOf(barFill).pivot = new Vector2(0f, 0.5f);
                    ViewKit.RectOf(barFill).localScale = new Vector3(Mathf.Clamp01(o.Probability), 1f, 1f);
                    Text d = UIKit.Label(oddsBox.transform, "D" + i, o.Description, 21, UIKit.Dim, TextAnchor.MiddleLeft);
                    UIKit.TopLeft(ViewKit.RectOf(d), 630f, y, 250f, 34f);
                    y += 48f;
                }
                Text note = UIKit.Label(oddsBox.transform, "Note", "Total probability: 100%.  One case = one outcome.  Duplicate weapons convert to coin compensation automatically.  Cases cannot be bought with real money.", 21, UIKit.Muted, TextAnchor.LowerLeft, FontStyle.Normal, true);
                UIKit.BottomLeft(ViewKit.RectOf(note), 26f, 18f, 840f, 60f);
            }

            // History panel
            UIKit.Clear(_historyPanel);
            Image histBox = UIKit.Panel(_historyPanel, "HistBox", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.Stretch(ViewKit.RectOf(histBox), 0f, 0f, 0f, 0f);
            Text hHead = UIKit.Label(histBox.transform, "Head", "CASE HISTORY", 28, UIKit.Blue, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(hHead), 26f, 20f, 500f, 36f);
            int total = App.Save.Cases.History.Count;
            const int pageSize = 6;
            int pages = Mathf.Max(1, (total + pageSize - 1) / pageSize);
            if (_historyPage >= pages) _historyPage = pages - 1;
            if (_historyPage < 0) _historyPage = 0;
            if (total == 0)
            {
                Text empty = UIKit.Label(histBox.transform, "Empty", "No cases opened yet.\nComplete any match to earn a Standard Case.", 26, UIKit.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, true);
                UIKit.Center(ViewKit.RectOf(empty), 0f, -10f, 800f, 90f);
            }
            else
            {
                float y = 68f;
                int added = 0;
                for (int i = total - 1 - _historyPage * pageSize; i >= 0 && added < pageSize; i--, added++)
                {
                    CaseHistoryEntry e = App.Save.Cases.History[i];
                    CaseDef cd = App.Catalog.FindCase(e.CaseId);
                    string when = System.DateTimeOffset.FromUnixTimeSeconds(e.UnixTime).UtcDateTime.ToString("MM-dd HH:mm") + " UTC";
                    Text line = UIKit.Label(histBox.transform, "H" + added, (cd != null ? cd.DisplayName : e.CaseId) + "  -  " + when, 20, UIKit.Muted, TextAnchor.MiddleLeft);
                    UIKit.TopLeft(ViewKit.RectOf(line), 26f, y, 840f, 26f);
                    Text reward = UIKit.Label(histBox.transform, "HR" + added, e.RewardDescription ?? "", 23, e.WasDuplicate ? UIKit.Gold : (e.WeaponId != "" ? UIKit.Green : UIKit.Ink), TextAnchor.MiddleLeft);
                    UIKit.TopLeft(ViewKit.RectOf(reward), 26f, y + 26f, 840f, 32f);
                    y += 64f;
                }
                if (pages > 1)
                {
                    Button prev = UIKit.Button(histBox.transform, "Prev", "<", UIKit.Panel2, UIKit.Ink, delegate { _historyPage = (_historyPage - 1 + pages) % pages; Refresh(); }, 24, UIKit.Line);
                    UIKit.BottomRight(ViewKit.RectOf(prev), 190f, 16f, 70f, 50f);
                    Button next = UIKit.Button(histBox.transform, "Next", ">", UIKit.Panel2, UIKit.Ink, delegate { _historyPage = (_historyPage + 1) % pages; Refresh(); }, 24, UIKit.Line);
                    UIKit.BottomRight(ViewKit.RectOf(next), 20f, 16f, 70f, 50f);
                    Text pg = UIKit.Label(histBox.transform, "Pages", (_historyPage + 1) + " / " + pages, 22, UIKit.Dim, TextAnchor.MiddleRight, FontStyle.Bold);
                    UIKit.BottomRight(ViewKit.RectOf(pg), 100f, 24f, 80f, 30f);
                }
            }
        }

        private void OpenCase(CaseDef def)
        {
            if (_revealPhase != 0 || def == null) return;
            if (CaseService.GetCaseCount(App.Save, def.Id) <= 0)
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast("You have no " + def.DisplayName + ".");
                return;
            }
            CaseOpenResult result = CaseService.OpenCase(App.Save, def.Id, App.Rng, App.Catalog, App.NowUnix);
            if (!result.Success)
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast(result.Message);
                return;
            }
            App.SaveNow();
            App.NotifySaveChanged();
            App.RefreshLoadout();
            _pendingResult = result;
            _pendingDef = def;
            _revealPhase = 1;
            _revealTimer = 1.1f;
            _revealOverlay.gameObject.SetActive(true);
            _revealTitle.text = "";
            _revealBody.text = "";
            _revealSpin.gameObject.SetActive(true);
            _revealSpin.text = "OPENING " + def.DisplayName.ToUpperInvariant() + "...";
            _revealContinue.gameObject.SetActive(false);
            App.Audio.Play(SoundId.CaseOpen, 0.85f);
        }

        private void DismissReveal()
        {
            if (_revealPhase != 2) return;
            _revealPhase = 0;
            _revealOverlay.gameObject.SetActive(false);
            App.PlayUiSound(SoundId.UiClick, 0.5f);
            Refresh();
        }

        public override void Tick(float dt)
        {
            if (_revealPhase == 1)
            {
                _revealTimer -= dt;
                _revealSpin.text = "OPENING " + (_pendingDef != null ? _pendingDef.DisplayName.ToUpperInvariant() : "CASE") + "...";
                if (_revealTimer <= 0f) ShowReveal();
            }
        }

        private void ShowReveal()
        {
            _revealPhase = 2;
            CaseOpenResult r = _pendingResult;
            if (r == null) { _revealPhase = 0; _revealOverlay.gameObject.SetActive(false); return; }
            _revealSpin.gameObject.SetActive(false);
            _revealContinue.gameObject.SetActive(true);
            CaseOutcomeType outcome = r.Entry != null ? r.Entry.Outcome : CaseOutcomeType.Nothing;
            string title;
            Color color;
            switch (outcome)
            {
                case CaseOutcomeType.Xp: title = "XP REWARD"; color = UIKit.Blue; break;
                case CaseOutcomeType.Coins: title = "COIN REWARD"; color = UIKit.Gold; break;
                case CaseOutcomeType.WeaponUnlock: title = "WEAPON UNLOCKED!"; color = UIKit.Green; break;
                case CaseOutcomeType.RareWeaponUnlock: title = "RARE WEAPON!"; color = UIKit.Purple; break;
                default: title = "EMPTY COMPARTMENT"; color = UIKit.Muted; break;
            }
            if (r.DuplicateConverted) { title = "DUPLICATE CONVERTED"; color = UIKit.Gold; }
            _revealTitle.text = title;
            _revealTitle.color = color;
            string body = r.Entry != null ? r.Entry.RewardDescription : r.Message;
            if (r.LevelUps != null && r.LevelUps.Count > 0)
            {
                LevelUpEvent last = r.LevelUps[r.LevelUps.Count - 1];
                body += "\n\nLEVEL UP!  LEVEL " + last.NewLevel + (string.IsNullOrEmpty(last.Title) ? "" : "  -  " + last.Title);
                if (last.CoinsAwarded > 0) body += "  (+" + last.CoinsAwarded + " coins)";
                App.Audio.Play(SoundId.LevelUp, 0.8f);
            }
            if (r.AchievementsUnlocked != null && r.AchievementsUnlocked.Count > 0)
            {
                for (int i = 0; i < r.AchievementsUnlocked.Count; i++)
                    body += "\nACHIEVEMENT: " + r.AchievementsUnlocked[i].DisplayName + " (+" + r.AchievementsUnlocked[i].RewardCoins + " coins)";
            }
            _revealBody.text = body;
            if (outcome == CaseOutcomeType.WeaponUnlock || outcome == CaseOutcomeType.RareWeaponUnlock) App.Audio.Play(SoundId.CaseRare, 0.9f);
            else if (outcome == CaseOutcomeType.Nothing) App.Audio.Play(SoundId.Defeat, 0.5f);
            else App.Audio.Play(SoundId.CaseReveal, 0.9f);
            if (App.Save.Settings.HapticsEnabled && (outcome == CaseOutcomeType.WeaponUnlock || outcome == CaseOutcomeType.RareWeaponUnlock)) Handheld.Vibrate();
        }
    }

    // ============================================================================================ PROFILE

    public sealed class ProfileView : UiView
    {
        private Text _coinsText;
        private Text _nameText, _levelText, _xpText, _coinsBig;
        private Image _xpFill;
        private InputField _nameInput;
        private RectTransform _statsGrid;
        private Text _dailyText, _dailyProgress;
        private Image _dailyFill;
        private Button _dailyBtn;
        private InputField _unused;
        private readonly Button[] _tabButtons = new Button[3];
        private RectTransform _tabContent;
        private int _tab; // 0 achievements, 1 match history, 2 weapons
        private int _achPage, _histPage;
        private const int AchPageSize = 5;
        private const int HistPageSize = 5;

        public void Build(GameApp app, UIRoot ui, Transform layer)
        {
            App = app;
            UI = ui;
            Root = ViewKit.CreateRoot(layer, "Profile");
            RectTransform root = Root;
            ViewKit.TopBar(root, "PLAYER PROFILE", "Your progress is stored only on this device.", ui, delegate
            {
                app.PlayUiSound(SoundId.UiBack, 0.6f);
                ui.ShowMainMenu();
            }, out _coinsText);

            // Top card
            Image card = UIKit.Panel(root, "Card", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.TopLeft(ViewKit.RectOf(card), 44f, 150f, 1832f, 190f);
            _nameText = UIKit.Label(card.transform, "Name", "OPERATOR", 44, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(_nameText), 28f, 18f, 560f, 54f);
            _levelText = UIKit.Label(card.transform, "Level", "LEVEL 1", 32, UIKit.Blue, TextAnchor.UpperRight, FontStyle.Bold);
            UIKit.TopRight(ViewKit.RectOf(_levelText), 28f, 22f, 400f, 44f);
            Image xpBg = UIKit.Box(card.transform, "XpBg", UIKit.BoxSprite(UIKit.Panel3, 8), Color.white);
            UIKit.TopLeft(ViewKit.RectOf(xpBg), 28f, 80f, 900f, 22f);
            _xpFill = UIKit.Box(xpBg.transform, "Fill", UIKit.BoxSprite(UIKit.Blue, 8), Color.white);
            UIKit.Stretch(ViewKit.RectOf(_xpFill), 2f, 2f, 2f, 2f);
            ViewKit.RectOf(_xpFill).pivot = new Vector2(0f, 0.5f);
            _xpText = UIKit.Label(card.transform, "XpText", "", 24, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(_xpText), 28f, 112f, 700f, 32f);
            _coinsBig = UIKit.Label(card.transform, "CoinsBig", "", 30, UIKit.Gold, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(_coinsBig), 28f, 144f, 700f, 36f);

            _nameInput = UIKit.Input(card.transform, "NameInput", "New name (max 16)", "", 26, 16, InputField.ContentType.Name);
            UIKit.TopRight(ViewKit.RectOf(_nameInput), 210f, 104f, 380f, 64f);
            Button rename = UIKit.Button(card.transform, "Rename", "RENAME", UIKit.Panel3, UIKit.Ink, Rename, 25, UIKit.Line);
            UIKit.TopRight(ViewKit.RectOf(rename), 28f, 104f, 170f, 64f);

            // Daily challenge mini panel
            Image daily = UIKit.Panel(card.transform, "Daily", new Color(0.045f, 0.065f, 0.095f, 1f), 16, UIKit.Line, 2);
            UIKit.TopRight(ViewKit.RectOf(daily), 28f, 18f, 640f, 76f);
            _dailyText = UIKit.Label(daily.transform, "DailyText", "", 22, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(_dailyText), 16f, 8f, 420f, 30f);
            Image dBarBg = UIKit.Box(daily.transform, "BarBg", UIKit.BoxSprite(UIKit.Panel3, 8), Color.white);
            UIKit.BottomLeft(ViewKit.RectOf(dBarBg), 16f, 14f, 300f, 16f);
            _dailyFill = UIKit.Box(dBarBg.transform, "Fill", UIKit.BoxSprite(UIKit.Gold, 8), Color.white);
            UIKit.Stretch(ViewKit.RectOf(_dailyFill), 2f, 2f, 2f, 2f);
            ViewKit.RectOf(_dailyFill).pivot = new Vector2(0f, 0.5f);
            _dailyProgress = UIKit.Label(daily.transform, "DailyProgress", "", 19, UIKit.Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.BottomLeft(ViewKit.RectOf(_dailyProgress), 324f, 10f, 130f, 24f);
            _dailyBtn = UIKit.Button(daily.transform, "Claim", "CLAIM", UIKit.Gold, new Color(0.08f, 0.06f, 0.02f, 1f), ClaimDaily, 21);
            UIKit.RightCenter(ViewKit.RectOf(_dailyBtn), 12f, 0f, 130f, 52f);

            // Stats grid (left)
            _statsGrid = UIKit.Node(root, "Stats");
            UIKit.TopLeft(_statsGrid, 44f, 360f, 620f, 680f);

            // Tabs + content (right)
            string[] tabs = { "ACHIEVEMENTS", "MATCH HISTORY", "WEAPONS" };
            for (int i = 0; i < 3; i++)
            {
                int t = i;
                Button b = UIKit.Button(root, "Tab" + i, tabs[i], UIKit.Panel2, UIKit.Dim, delegate
                {
                    _tab = t;
                    App.PlayUiSound(SoundId.UiClick, 0.5f);
                    Refresh();
                }, 24, UIKit.Line);
                UIKit.TopLeft(ViewKit.RectOf(b), 692f + i * 398f, 360f, 388f, 62f);
                _tabButtons[i] = b;
            }
            Image tabBg = UIKit.Panel(root, "TabBg", new Color(0.063f, 0.09f, 0.13f, 0.95f), 20, UIKit.Line, 2);
            UIKit.TopLeft(ViewKit.RectOf(tabBg), 692f, 432f, 1184f, 606f);
            _tabContent = UIKit.Node(root, "TabContent");
            UIKit.TopLeft(_tabContent, 712f, 448f, 1144f, 574f);
            _unused = null;
        }

        private void Rename()
        {
            string raw = _nameInput != null ? _nameInput.text : "";
            string clean = SaveValidator.SanitizeUsername(raw, App.Save.Profile.PlayerId);
            if (string.IsNullOrEmpty(clean))
            {
                UI.Toast("Enter a name with letters or numbers.");
                return;
            }
            App.Save.Profile.Username = clean;
            App.SaveNow();
            App.NotifySaveChanged();
            App.PlayUiSound(SoundId.UiConfirm, 0.6f);
            UI.Toast("Name changed to " + clean + ".");
            Refresh();
        }

        private void ClaimDaily()
        {
            if (!DailyChallengeService.CanClaim(App.Save, App.Catalog, App.NowUnix))
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast("Daily challenge is not complete yet.");
                return;
            }
            int before = ProgressionService.GetLevel(App.Save, App.Catalog);
            OperationResult r = DailyChallengeService.TryClaim(App.Save, App.Catalog, App.NowUnix);
            if (!r.Success)
            {
                App.PlayUiSound(SoundId.Error, 0.6f);
                UI.Toast(r.Message);
                return;
            }
            int after = ProgressionService.GetLevel(App.Save, App.Catalog);
            App.SaveNow();
            App.NotifySaveChanged();
            App.PlayUiSound(SoundId.Purchase, 0.8f);
            UI.Toast(r.Message);
            if (after > before) { App.Audio.Play(SoundId.LevelUp, 0.8f); UI.Flash("LEVEL UP!  LEVEL " + after, UIKit.Gold, 2.2f); }
            Refresh();
        }

        public override void Refresh()
        {
            ViewKit.RefreshCoins(_coinsText, App);
            SaveData save = App.Save;
            EconomyConfig config = App.Catalog.Config;
            int level;
            long into, next;
            float progress = ProgressionService.GetLevelProgress(save.Profile.TotalXp, config, out level, out into, out next);
            _nameText.text = (save.Profile.Username ?? "Operator").ToUpperInvariant();
            _levelText.text = "LEVEL " + level;
            ViewKit.RectOf(_xpFill).localScale = new Vector3(Mathf.Clamp01(progress), 1f, 1f);
            _xpText.text = level >= config.MaxLevel ? "MAX LEVEL" : UIKit.Coins(into) + " / " + UIKit.Coins(next) + " XP to next level   (total " + UIKit.Coins(save.Profile.TotalXp) + " XP)";
            _coinsBig.text = "OFFGRID COINS: " + UIKit.Coins(save.Wallet.Coins) + "   (earned " + UIKit.Coins(save.Wallet.TotalCoinsEarned) + ", spent " + UIKit.Coins(save.Wallet.TotalCoinsSpent) + ")";
            if (_nameInput != null && !_nameInput.isFocused) _nameInput.text = "";

            DailyChallengeDef daily = DailyChallengeService.GetTodayDef(save, App.Catalog);
            if (daily != null)
            {
                float goal = Mathf.Max(1f, save.DailyChallenge.Goal);
                float p = Mathf.Clamp(save.DailyChallenge.Progress, 0f, goal);
                _dailyText.text = "DAILY: " + daily.Title.ToUpperInvariant() + " - " + daily.Description;
                ViewKit.RectOf(_dailyFill).localScale = new Vector3(Mathf.Clamp01(p / goal), 1f, 1f);
                _dailyProgress.text = Mathf.FloorToInt(p) + "/" + Mathf.RoundToInt(goal);
                bool canClaim = DailyChallengeService.CanClaim(save, App.Catalog, App.NowUnix);
                if (save.DailyChallenge.Claimed) UIKit.SetButton(_dailyBtn, "CLAIMED", false, UIKit.Panel3);
                else if (canClaim) UIKit.SetButton(_dailyBtn, "CLAIM", true, UIKit.Gold);
                else UIKit.SetButton(_dailyBtn, "LOCKED", false, UIKit.Panel3);
            }

            // Stats grid
            UIKit.Clear(_statsGrid);
            StatsData st = save.Stats;
            string[,] rows =
            {
                { "Matches played", st.MatchesPlayed.ToString() },
                { "Wins", st.Wins.ToString() },
                { "Losses", st.Losses.ToString() },
                { "Win rate", st.Wins + st.Losses > 0 ? Mathf.RoundToInt(100f * st.Wins / (st.Wins + st.Losses)) + "%" : "-" },
                { "Eliminations", st.Eliminations.ToString() },
                { "Deaths", st.Deaths.ToString() },
                { "K/D ratio", st.Deaths > 0 ? ((float)st.Eliminations / st.Deaths).ToString("0.00") : st.Eliminations.ToString() },
                { "Best survival wave", st.BestSurvivalWave.ToString() },
                { "Waves cleared", st.TotalWavesCleared.ToString() },
                { "Missions completed", st.MissionsCompleted.ToString() },
                { "Cases opened", st.CasesOpened.ToString() },
                { "Multiplayer matches", st.MultiplayerMatches.ToString() },
                { "Total score", UIKit.Coins(st.TotalScore) },
                { "Play time", UIKit.Time(st.PlayTimeSeconds) },
                { "Weapons owned", save.Inventory.OwnedWeapons.Count + " / " + App.Catalog.Weapons.Count }
            };
            int count = rows.GetLength(0);
            for (int i = 0; i < count; i++)
            {
                int col = i % 2;
                int row = i / 2;
                Image cell = UIKit.Panel(_statsGrid, "Cell" + i, new Color(0.063f, 0.09f, 0.13f, 0.95f), 14, UIKit.Line, 2);
                UIKit.TopLeft(ViewKit.RectOf(cell), 2f + col * 312f, 2f + row * 86f, 302f, 78f);
                Text label = UIKit.Label(cell.transform, "L", rows[i, 0], 21, UIKit.Dim, TextAnchor.UpperLeft, FontStyle.Bold);
                UIKit.TopLeft(ViewKit.RectOf(label), 16f, 10f, 270f, 28f);
                Text val = UIKit.Label(cell.transform, "V", rows[i, 1], 30, UIKit.Ink, TextAnchor.LowerLeft, FontStyle.Bold);
                UIKit.BottomLeft(ViewKit.RectOf(val), 16f, 8f, 270f, 38f);
            }

            // Tabs
            for (int i = 0; i < 3; i++)
            {
                UiButtonRef reff = UIKit.Ref(_tabButtons[i]);
                if (reff == null) continue;
                bool active = i == _tab;
                reff.FillColor = active ? UIKit.Blue : UIKit.Panel2;
                reff.Background.sprite = active ? UIKit.BoxSpriteBordered(UIKit.Blue, UIKit.Blue, 14, 2) : UIKit.BoxSpriteBordered(UIKit.Panel2, UIKit.Line, 14, 2);
                reff.Label.color = active ? Color.white : UIKit.Dim;
            }

            UIKit.Clear(_tabContent);
            if (_tab == 0) BuildAchievements();
            else if (_tab == 1) BuildHistory();
            else BuildWeapons(save);
        }

        private void BuildAchievements()
        {
            List<AchievementDef> defs = App.Catalog.Achievements;
            int pages = Mathf.Max(1, (defs.Count + AchPageSize - 1) / AchPageSize);
            if (_achPage >= pages) _achPage = pages - 1;
            if (_achPage < 0) _achPage = 0;
            int start = _achPage * AchPageSize;
            for (int i = 0; i < AchPageSize && start + i < defs.Count; i++)
            {
                AchievementDef def = defs[start + i];
                AchievementState state = AchievementService.GetState(App.Save, def.Id);
                bool unlocked = state != null && state.Unlocked;
                float prog = state != null ? Mathf.Clamp01(state.Progress / Mathf.Max(1f, def.Target)) : 0f;
                Image row = UIKit.Panel(_tabContent, "Ach" + i, unlocked ? new Color(0.07f, 0.12f, 0.11f, 0.95f) : UIKit.Panel2, 14, unlocked ? UIKit.Green : UIKit.Line, 2);
                UIKit.TopLeft(ViewKit.RectOf(row), 0f, i * 104f, 1144f, 96f);
                Text name = UIKit.Label(row.transform, "Name", def.DisplayName + (unlocked ? "  -  UNLOCKED" : ""), 26, unlocked ? UIKit.Green : UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
                UIKit.TopLeft(ViewKit.RectOf(name), 20f, 10f, 640f, 34f);
                Text desc = UIKit.Label(row.transform, "Desc", def.Description, 21, UIKit.Dim, TextAnchor.LowerLeft);
                UIKit.BottomLeft(ViewKit.RectOf(desc), 20f, 12f, 640f, 30f);
                Text val = UIKit.Label(row.transform, "Val", unlocked ? "DONE" : (Mathf.FloorToInt(state != null ? state.Progress : 0f) + " / " + Mathf.RoundToInt(def.Target)), 22, unlocked ? UIKit.Green : UIKit.Dim, TextAnchor.UpperRight, FontStyle.Bold);
                UIKit.TopRight(ViewKit.RectOf(val), 20f, 12f, 200f, 30f);
                Image barBg = UIKit.Box(row.transform, "BarBg", UIKit.BoxSprite(UIKit.Panel3, 8), Color.white);
                UIKit.RightCenter(ViewKit.RectOf(barBg), 20f, 4f, 330f, 18f);
                Image barFill = UIKit.Box(barBg.transform, "Fill", UIKit.BoxSprite(unlocked ? UIKit.Green : UIKit.Blue, 8), Color.white);
                UIKit.Stretch(ViewKit.RectOf(barFill), 2f, 2f, 2f, 2f);
                ViewKit.RectOf(barFill).pivot = new Vector2(0f, 0.5f);
                ViewKit.RectOf(barFill).localScale = new Vector3(prog, 1f, 1f);
                string reward = "+" + def.RewardCoins + " coins" + (!string.IsNullOrEmpty(def.RewardCaseId) ? " + case" : "");
                Text rw = UIKit.Label(row.transform, "Reward", reward, 20, UIKit.Gold, TextAnchor.LowerRight, FontStyle.Bold);
                UIKit.BottomRight(ViewKit.RectOf(rw), 20f, 12f, 330f, 28f);
            }
            AddPager(pages, _achPage, delegate(int delta) { _achPage += delta; if (_achPage < 0) _achPage = pages - 1; if (_achPage >= pages) _achPage = 0; Refresh(); });
        }

        private void BuildHistory()
        {
            List<MatchRecord> hist = App.Save.MatchHistory;
            int pages = Mathf.Max(1, (hist.Count + HistPageSize - 1) / HistPageSize);
            if (_histPage >= pages) _histPage = pages - 1;
            if (_histPage < 0) _histPage = 0;
            if (hist.Count == 0)
            {
                Text empty = UIKit.Label(_tabContent, "Empty", "No matches recorded yet.\nPlay any mode to start your history.", 28, UIKit.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, true);
                UIKit.Center(ViewKit.RectOf(empty), 0f, 0f, 1000f, 100f);
                return;
            }
            int newestFirst = hist.Count - 1 - _histPage * HistPageSize;
            for (int i = 0; i < HistPageSize && newestFirst - i >= 0; i++)
            {
                MatchRecord m = hist[newestFirst - i];
                bool won = m.Won;
                Image row = UIKit.Panel(_tabContent, "Match" + i, UIKit.Panel2, 14, UIKit.Line, 2);
                UIKit.TopLeft(ViewKit.RectOf(row), 0f, i * 104f, 1144f, 96f);
                string when = System.DateTimeOffset.FromUnixTimeSeconds(m.UnixTime).UtcDateTime.ToString("MM-dd HH:mm") + " UTC";
                Text title = UIKit.Label(row.transform, "Title", UIKit.ModeName(m.Mode) + "  |  " + (m.Mode == GameMode.Training ? "PRACTICE" : (won ? "WIN" : "LOSS")) + "  |  " + when, 24, won ? UIKit.Green : UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
                UIKit.TopLeft(ViewKit.RectOf(title), 20f, 10f, 1100f, 34f);
                string detail = CombatMath.DifficultyName(m.Difficulty) + "  |  Score " + m.Score + "  |  Eliminations " + m.Eliminations + "  |  Deaths " + m.Deaths + "  |  Waves " + m.WavesCleared + "  |  Time " + UIKit.Time(m.DurationSeconds);
                Text d = UIKit.Label(row.transform, "Detail", detail, 21, UIKit.Dim, TextAnchor.LowerLeft);
                UIKit.BottomLeft(ViewKit.RectOf(d), 20f, 10f, 760f, 30f);
                string reward = m.RewardsEligible ? "+" + m.CoinsEarned + " coins  +" + m.XpEarned + " XP" : "No rewards";
                if (!string.IsNullOrEmpty(m.CaseAwarded))
                {
                    CaseDef cd = App.Catalog.FindCase(m.CaseAwarded);
                    reward += "  + " + (cd != null ? cd.DisplayName : m.CaseAwarded);
                }
                Text r = UIKit.Label(row.transform, "Reward", reward, 21, m.RewardsEligible ? UIKit.Gold : UIKit.Muted, TextAnchor.LowerRight, FontStyle.Bold);
                UIKit.BottomRight(ViewKit.RectOf(r), 20f, 10f, 480f, 30f);
            }
            AddPager(pages, _histPage, delegate(int delta) { _histPage += delta; if (_histPage < 0) _histPage = pages - 1; if (_histPage >= pages) _histPage = 0; Refresh(); });
        }

        private void BuildWeapons(SaveData save)
        {
            Text head = UIKit.Label(_tabContent, "Head", "UNLOCKED WEAPONS  (" + save.Inventory.OwnedWeapons.Count + " of " + App.Catalog.Weapons.Count + ")", 28, UIKit.Blue, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(ViewKit.RectOf(head), 4f, 2f, 1100f, 38f);
            for (int i = 0; i < save.Inventory.OwnedWeapons.Count && i < 10; i++)
            {
                WeaponDef def = App.Catalog.FindWeapon(save.Inventory.OwnedWeapons[i]);
                if (def == null) continue;
                int col = i % 2;
                int row = i / 2;
                Image cell = UIKit.Panel(_tabContent, "W" + i, UIKit.Panel2, 14, UIKit.Line, 2);
                UIKit.TopLeft(ViewKit.RectOf(cell), 2f + col * 572f, 54f + row * 100f, 562f, 92f);
                Color rarity = UIKit.RarityColor(def.Rarity);
                Text name = UIKit.Label(cell.transform, "Name", def.DisplayName, 26, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
                UIKit.TopLeft(ViewKit.RectOf(name), 18f, 10f, 400f, 34f);
                Text meta = UIKit.Label(cell.transform, "Meta", UIKit.CategoryName(def.Category) + "  |  " + def.Rarity.ToString().ToUpperInvariant(), 20, rarity, TextAnchor.LowerLeft, FontStyle.Bold);
                UIKit.BottomLeft(ViewKit.RectOf(meta), 18f, 10f, 400f, 28f);
                string equipped = save.Loadout.PrimaryWeaponId == def.Id ? "PRIMARY" : (save.Loadout.SecondaryWeaponId == def.Id ? "SECONDARY" : "");
                Text eq = UIKit.Label(cell.transform, "Eq", equipped, 20, UIKit.Orange, TextAnchor.MiddleRight, FontStyle.Bold);
                UIKit.RightCenter(ViewKit.RectOf(eq), 16f, 0f, 170f, 30f);
            }
            if (save.Inventory.OwnedWeapons.Count > 10)
            {
                Text more = UIKit.Label(_tabContent, "More", "+" + (save.Inventory.OwnedWeapons.Count - 10) + " more in the Armory", 22, UIKit.Muted, TextAnchor.LowerLeft);
                UIKit.BottomLeft(ViewKit.RectOf(more), 4f, 4f, 800f, 30f);
            }
        }

        private void AddPager(int pages, int current, UnityEngine.Events.UnityAction<int> onDelta)
        {
            if (pages <= 1) return;
            Button prev = UIKit.Button(_tabContent, "Prev", "<", UIKit.Panel2, UIKit.Ink, delegate { onDelta(-1); }, 24, UIKit.Line);
            UIKit.BottomRight(ViewKit.RectOf(prev), 270f, 0f, 80f, 46f);
            Button next = UIKit.Button(_tabContent, "Next", ">", UIKit.Panel2, UIKit.Ink, delegate { onDelta(1); }, 24, UIKit.Line);
            UIKit.BottomRight(ViewKit.RectOf(next), 0f, 0f, 80f, 46f);
            Text pg = UIKit.Label(_tabContent, "Pg", (current + 1) + " / " + pages, 22, UIKit.Dim, TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.BottomRight(ViewKit.RectOf(pg), 92f, 8f, 170f, 30f);
        }
    }
}
