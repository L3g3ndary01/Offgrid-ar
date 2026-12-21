using System;
using System.Collections.Generic;
using Offgrid.Core;

namespace Offgrid.Core.Tests
{
    /// <summary>Dependency-free test runner for the pure core logic. Exit code 0 means every check passed.</summary>
    public static class Program
    {
        private static int _passed;
        private static readonly List<string> Failures = new List<string>();
        private const long Now = 1790000000L; // fixed timestamp for deterministic tests

        private static void Check(bool condition, string name)
        {
            if (condition) { _passed++; return; }
            Failures.Add(name);
            Console.WriteLine("  FAIL: " + name);
        }

        private static void Equal<T>(T expected, T actual, string name)
        {
            bool ok = EqualityComparer<T>.Default.Equals(expected, actual);
            if (!ok) Console.WriteLine("    expected=" + expected + " actual=" + actual);
            Check(ok, name);
        }

        public static int Main(string[] args)
        {
            string filter = args.Length > 0 ? args[0] : null;
            var tests = new List<KeyValuePair<string, Action>>
            {
                Test("json_roundtrip", JsonRoundtrip),
                Test("new_save_defaults", NewSaveDefaults),
                Test("save_recovery", SaveRecoveryTests),
                Test("save_normalization", SaveNormalization),
                Test("wallet_rules", WalletRules),
                Test("progression", ProgressionTests),
                Test("marketplace_and_loadout", MarketplaceTests),
                Test("cases_odds", CaseOddsTests),
                Test("cases_opening_rules", CaseOpeningRules),
                Test("cases_distribution", CaseDistribution),
                Test("match_rewards", MatchRewardTests),
                Test("reward_caps_and_duplicates", RewardCapTests),
                Test("training_rewards", TrainingRewardTests),
                Test("achievements", AchievementTests),
                Test("daily_challenge", DailyChallengeTests),
                Test("combat_math", CombatMathTests),
                Test("zombie_horde", ZombieHordeTests),
                Test("solo_zombie_horde", SoloZombieHordeTests),
                Test("host_match_rules", HostMatchRulesTests),
                Test("targeting", TargetingMathTests),
                Test("mission_tracker", MissionTrackerTests),
                Test("zone_capture", ZoneCaptureTests),
                Test("full_gameplay_roundtrip", FullGameplayRoundtrip)
            };
            foreach (var test in tests)
            {
                if (filter != null && test.Key != filter) continue;
                int before = Failures.Count;
                try { test.Value(); }
                catch (Exception ex)
                {
                    Failures.Add(test.Key + " threw " + ex.GetType().Name + ": " + ex.Message);
                    Console.WriteLine("  EXCEPTION in " + test.Key + ": " + ex);
                }
                Console.WriteLine((Failures.Count == before ? "PASS " : "FAIL ") + test.Key);
            }
            Console.WriteLine();
            Console.WriteLine("Checks passed: " + _passed + ", failed: " + Failures.Count);
            if (Failures.Count > 0)
            {
                foreach (var f in Failures) Console.WriteLine(" - " + f);
                return 1;
            }
            return 0;
        }

        private static KeyValuePair<string, Action> Test(string name, Action action)
        {
            return new KeyValuePair<string, Action>(name, action);
        }

        private static SaveData NewSave(GameCatalog catalog)
        {
            return SaveCodec.CreateNew(catalog, Now);
        }

        // ------------------------------------------------------------------ tests

        private static void JsonRoundtrip()
        {
            var catalog = GameDefaults.CreateCatalog();
            var save = NewSave(catalog);
            save.Profile.Username = "Tester_01";
            save.Wallet.Coins = 1234;
            save.Inventory.OwnedWeapons.Add("ar_vanguard");
            save.MatchHistory.Add(new MatchRecord { MatchId = "m1", Mode = GameMode.Survival, Won = true, CoinsEarned = 450, XpEarned = 812, DurationSeconds = 123.5f });
            save.Cases.History.Add(new CaseHistoryEntry { OpenId = "o1", CaseId = GameDefaults.StandardCaseId, Outcome = CaseOutcomeType.Coins, Coins = 77, RewardDescription = "+77 \"quoted\" coins" });
            string json = SaveCodec.Serialize(save);
            SaveData loaded; string error;
            Check(SaveCodec.TryDeserialize(json, catalog, Now, out loaded, out error), "deserialize ok: " + error);
            Equal("Tester_01", loaded.Profile.Username, "username");
            Equal(1234L, loaded.Wallet.Coins, "coins");
            Check(loaded.Inventory.OwnedWeapons.Contains("ar_vanguard"), "weapon list");
            Equal(1, loaded.MatchHistory.Count, "match history count");
            Equal(GameMode.Survival, loaded.MatchHistory[0].Mode, "enum roundtrip");
            Check(Math.Abs(loaded.MatchHistory[0].DurationSeconds - 123.5f) < 0.001f, "float roundtrip");
            Check(loaded.Cases.History[0].RewardDescription.Contains("\"quoted\""), "escaped string roundtrip");
            Check(!SaveCodec.TryDeserialize("{ not json", catalog, Now, out loaded, out error), "bad json rejected");
            Check(!SaveCodec.TryDeserialize("", catalog, Now, out loaded, out error), "empty json rejected");
            Check(!SaveCodec.TryDeserialize("{\"Version\":99}", catalog, Now, out loaded, out error), "newer version rejected");
        }

        private static void NewSaveDefaults()
        {
            var catalog = GameDefaults.CreateCatalog();
            var save = NewSave(catalog);
            Equal(catalog.Config.StartingCoins, (int)save.Wallet.Coins, "starting coins");
            Check(save.Inventory.OwnedWeapons.Contains(GameDefaults.DefaultPistolId), "default pistol owned");
            Equal(1, ProgressionService.GetLevel(save, catalog), "starts at level 1");
            Equal(0L, save.Profile.TotalXp, "starts with 0 xp");
            Equal(4, save.Loadout.EquipmentSlots.Count, "four equipment slots");
            Equal("frag_grenade", save.Loadout.EquipmentSlots[0], "default slot 0");
            Equal(6, save.Inventory.Equipment.Count, "all starter equipment present");
            Equal(3, MarketplaceService.GetEquipmentCount(save, "frag_grenade"), "starter frag count");
            Equal(catalog.Achievements.Count, save.Achievements.Count, "achievement states created");
            Check(!string.IsNullOrEmpty(save.Profile.PlayerId), "player id");
            Check(SaveValidator.SanitizeUsername("  Bad Name!!  ", "abcd1234") == "Bad_Name", "username sanitized");
            Equal(16, SaveValidator.SanitizeUsername("ABCDEFGHIJKLMNOPQRSTUVWXYZ", "x").Length, "username length cap");
        }

        private static void SaveRecoveryTests()
        {
            var catalog = GameDefaults.CreateCatalog();
            var save = NewSave(catalog);
            save.Wallet.Coins = 777;
            string good = SaveCodec.Serialize(save);

            var r1 = SaveCodec.Recover(good, null, catalog, Now);
            Check(!r1.LoadedFromBackup && !r1.CreatedNew, "primary loads");
            Equal(777L, r1.Data.Wallet.Coins, "primary coins");

            var r2 = SaveCodec.Recover("{corrupt", good, catalog, Now);
            Check(r2.LoadedFromBackup, "backup used when primary corrupt");
            Equal(777L, r2.Data.Wallet.Coins, "backup coins");

            var r3 = SaveCodec.Recover(null, "also corrupt", catalog, Now);
            Check(r3.CreatedNew, "new profile when both missing/corrupt");
            Equal(catalog.Config.StartingCoins, (int)r3.Data.Wallet.Coins, "new profile coins");

            var r4 = SaveCodec.Recover("", good, catalog, Now);
            Check(r4.LoadedFromBackup, "missing primary falls back to backup");

            // Truncated JSON must be rejected, not silently accepted.
            string truncated = good.Substring(0, good.Length / 2);
            SaveData d; string err;
            Check(!SaveCodec.TryDeserialize(truncated, catalog, Now, out d, out err), "truncated save rejected");
        }

        private static void SaveNormalization()
        {
            var catalog = GameDefaults.CreateCatalog();
            var save = NewSave(catalog);
            save.Version = 0;
            save.Wallet.Coins = -500;
            save.Wallet.TotalCoinsEarned = -1;
            save.Profile.TotalXp = -100;
            save.Settings.AimSensitivity = 99f;
            save.Inventory.OwnedWeapons.Add("weapon_that_does_not_exist");
            save.Inventory.OwnedWeapons.Add("ar_vanguard");
            save.Inventory.OwnedWeapons.Add("ar_vanguard");
            save.Inventory.Equipment.Add(new EquipmentStack { EquipmentId = "frag_grenade", Count = 99 });
            save.Loadout.PrimaryWeaponId = "not_owned";
            save.Loadout.EquipmentSlots = new List<string> { "frag_grenade", "frag_grenade", "unknown", "heal_device" };
            string json = SaveCodec.Serialize(save);
            SaveData loaded; string error;
            Check(SaveCodec.TryDeserialize(json, catalog, Now, out loaded, out error), "legacy save migrates: " + error);
            Equal(SaveCodec.CurrentVersion, loaded.Version, "version upgraded");
            Equal(0L, loaded.Wallet.Coins, "negative coins clamped");
            Equal(0L, loaded.Profile.TotalXp, "negative xp clamped");
            Check(loaded.Settings.AimSensitivity >= 0.3f && loaded.Settings.AimSensitivity <= 2.5f, "sensitivity clamped");
            Check(!loaded.Inventory.OwnedWeapons.Contains("weapon_that_does_not_exist"), "unknown weapon removed");
            Equal(1, CountOf(loaded.Inventory.OwnedWeapons, "ar_vanguard"), "duplicate weapon removed");
            Check(loaded.Inventory.OwnedWeapons.Contains(GameDefaults.DefaultPistolId), "default pistol restored");
            Equal("", loaded.Loadout.PrimaryWeaponId, "unowned primary cleared");
            Equal(GameDefaults.DefaultPistolId, loaded.Loadout.SecondaryWeaponId, "secondary fixed");
            Check(MarketplaceService.GetEquipmentCount(loaded, "frag_grenade") <= 6, "equipment clamped to max");
            Equal(4, loaded.Loadout.EquipmentSlots.Count, "slots length 4");
            Equal("", loaded.Loadout.EquipmentSlots[1], "duplicate equipment slot cleared");
            Equal("", loaded.Loadout.EquipmentSlots[2], "unknown equipment slot cleared");
            Equal("heal_device", loaded.Loadout.EquipmentSlots[3], "valid slot kept");
        }

        private static int CountOf(List<string> list, string value)
        {
            int n = 0;
            for (int i = 0; i < list.Count; i++) if (list[i] == value) n++;
            return n;
        }

        private static void WalletRules()
        {
            var catalog = GameDefaults.CreateCatalog();
            var config = catalog.Config;
            var save = NewSave(catalog);
            long start = save.Wallet.Coins;

            Check(EconomyService.GrantCoins(save, 100, TransactionType.MatchComplete, "test", "evt:1", Now, config).Success, "grant ok");
            Equal(start + 100, save.Wallet.Coins, "balance after grant");
            Check(!EconomyService.GrantCoins(save, 100, TransactionType.MatchComplete, "test", "evt:1", Now, config).Success, "duplicate event rejected");
            Equal(start + 100, save.Wallet.Coins, "balance unchanged after duplicate");
            Check(!EconomyService.GrantCoins(save, 0, TransactionType.Adjustment, "zero", "evt:2", Now, config).Success, "zero grant rejected");
            Check(!EconomyService.GrantCoins(save, -50, TransactionType.Adjustment, "negative", "evt:3", Now, config).Success, "negative grant rejected");
            Check(!EconomyService.GrantCoins(save, EconomyService.MaxSingleGrant + 1, TransactionType.Adjustment, "huge", "evt:4", Now, config).Success, "oversized grant rejected");

            Check(!EconomyService.SpendCoins(save, 100000, TransactionType.MarketplacePurchase, "too much", "", Now, config).Success, "overspend rejected");
            Equal(start + 100, save.Wallet.Coins, "balance unchanged after overspend");
            Check(EconomyService.SpendCoins(save, 50, TransactionType.MarketplacePurchase, "buy", "spend:1", Now, config).Success, "spend ok");
            Equal(start + 50, save.Wallet.Coins, "balance after spend");
            Check(!EconomyService.SpendCoins(save, 50, TransactionType.MarketplacePurchase, "buy", "spend:1", Now, config).Success, "duplicate spend rejected");
            Equal(start + 50, save.Wallet.Coins, "balance unchanged after duplicate spend");
            Check(save.Wallet.TotalCoinsEarned >= 100, "total earned tracked");
            Check(save.Wallet.TotalCoinsSpent == 50, "total spent tracked");
            Check(save.Transactions.Count >= 2, "transactions recorded");
            Check(save.Transactions[save.Transactions.Count - 1].Amount == -50, "spend transaction negative");
            Equal((int)(start + 50), (int)save.Transactions[save.Transactions.Count - 1].BalanceAfter, "balance after recorded");
            Check(save.Wallet.Coins >= 0, "never negative");
        }

        private static void ProgressionTests()
        {
            var catalog = GameDefaults.CreateCatalog();
            var config = catalog.Config;
            Equal(0L, ProgressionService.TotalXpForLevel(1, config), "level 1 needs 0");
            Check(ProgressionService.XpToNextLevel(2, config) > ProgressionService.XpToNextLevel(1, config), "curve grows");
            Equal(5, ProgressionService.LevelFromTotalXp(ProgressionService.TotalXpForLevel(5, config), config), "level from total xp exact");
            Equal(4, ProgressionService.LevelFromTotalXp(ProgressionService.TotalXpForLevel(5, config) - 1, config), "one xp short");
            Equal(config.MaxLevel, ProgressionService.LevelFromTotalXp(999999999L, config), "level cap");

            var save = NewSave(catalog);
            long xpForLevel4 = ProgressionService.TotalXpForLevel(4, config);
            var ups = ProgressionService.ApplyXp(save, xpForLevel4, catalog, Now);
            Equal(3, ups.Count, "three level ups from 1 to 4");
            Equal(2, ups[0].NewLevel, "first level up is 2");
            Equal(4, ups[2].NewLevel, "last level up is 4");
            Check(ups[0].CoinsAwarded == 50, "level 2 reward coins");
            Check(ups[1].CoinsAwarded == 100, "level 3 reward coins");
            Equal(4, ProgressionService.GetLevel(save, catalog), "level 4 reached");
            long coinsAfter = save.Wallet.Coins;
            // Re-applying XP equal to level 4 total must not repeat earlier milestones.
            var more = ProgressionService.ApplyXp(save, 1, catalog, Now);
            Equal(0, more.Count, "no level up on +1 xp");
            Equal(coinsAfter, save.Wallet.Coins, "no repeated milestone coins");
            Equal(3, save.ClaimedLevelRewards.Count, "three milestones claimed");

            // Advance to level 7: Advanced Case at level 7.
            long toLevel7 = ProgressionService.TotalXpForLevel(7, config);
            long need = toLevel7 - save.Profile.TotalXp;
            var ups2 = ProgressionService.ApplyXp(save, need, catalog, Now);
            Equal(7, ProgressionService.GetLevel(save, catalog), "level 7 reached");
            bool gotCase = false;
            for (int i = 0; i < ups2.Count; i++) if (ups2[i].NewLevel == 7 && ups2[i].CaseAwarded == GameDefaults.AdvancedCaseId) gotCase = true;
            Check(gotCase, "level 7 grants advanced case");
            Equal(1, CaseService.GetCaseCount(save, GameDefaults.AdvancedCaseId), "advanced case in inventory");

            int level; long into, next;
            float p = ProgressionService.GetLevelProgress(save.Profile.TotalXp, config, out level, out into, out next);
            Equal(7, level, "progress level");
            Check(p >= 0f && p <= 1f, "progress in range");
            Check(!string.IsNullOrEmpty(ProgressionService.XpBarText(save, catalog)), "xp bar text");
        }

        private static void MarketplaceTests()
        {
            var catalog = GameDefaults.CreateCatalog();
            var save = NewSave(catalog);

            // Level gate: ar_vanguard needs level 3.
            var r = MarketplaceService.PurchaseWeapon(save, "ar_vanguard", catalog, Now);
            Check(!r.Success && r.Code == ResultCode.LevelLocked, "level lock enforced");

            // Reach level 5.
            ProgressionService.ApplyXp(save, ProgressionService.TotalXpForLevel(5, catalog.Config), catalog, Now);
            save.Wallet.Coins = 400;
            r = MarketplaceService.PurchaseWeapon(save, "ar_vanguard", catalog, Now);
            Check(!r.Success && r.Code == ResultCode.InsufficientFunds, "insufficient funds enforced");
            Equal(400L, save.Wallet.Coins, "coins untouched on failed purchase");

            save.Wallet.Coins = 600;
            r = MarketplaceService.PurchaseWeapon(save, "ar_vanguard", catalog, Now);
            Check(r.Success, "purchase succeeds");
            Equal(100L, save.Wallet.Coins, "price deducted");
            Check(MarketplaceService.IsOwned(save, "ar_vanguard"), "weapon owned");
            Equal("ar_vanguard", save.Loadout.PrimaryWeaponId, "auto-equipped in empty primary");
            r = MarketplaceService.PurchaseWeapon(save, "ar_vanguard", catalog, Now);
            Check(!r.Success && r.Code == ResultCode.AlreadyOwned, "duplicate purchase blocked");
            Equal(100L, save.Wallet.Coins, "no double charge");

            // Free weapon purchase path.
            save.Wallet.Coins = 500;
            r = MarketplaceService.PurchaseWeapon(save, "pistol_deagle", catalog, Now);
            Check(r.Success, "cheap weapon bought at level 5");

            // Equip / swap rules
            Check(MarketplaceService.EquipWeapon(save, true, "pistol_tactical", catalog).Success, "equip owned pistol as primary");
            Equal("pistol_tactical", save.Loadout.PrimaryWeaponId, "primary set");
            Equal("ar_vanguard", save.Loadout.SecondaryWeaponId, "swap moved old primary to secondary");
            Check(!MarketplaceService.EquipWeapon(save, false, "heavy_elite", catalog).Success, "cannot equip unowned");
            Equal("pistol_tactical", save.Loadout.PrimaryWeaponId, "primary unchanged after failed equip");

            // Equipment
            save.Wallet.Coins = 1000;
            int before = MarketplaceService.GetEquipmentCount(save, "frag_grenade");
            r = MarketplaceService.PurchaseEquipment(save, "frag_grenade", 2, catalog, Now);
            Check(r.Success, "equipment purchase ok");
            Equal(before + 2, MarketplaceService.GetEquipmentCount(save, "frag_grenade"), "equipment count added");
            Equal(1000 - 120L, save.Wallet.Coins, "equipment price charged");
            r = MarketplaceService.PurchaseEquipment(save, "frag_grenade", 100, catalog, Now);
            Check(r.Success, "partial purchase up to cap");
            Equal(6, MarketplaceService.GetEquipmentCount(save, "frag_grenade"), "equipment capped at max");
            r = MarketplaceService.PurchaseEquipment(save, "frag_grenade", 1, catalog, Now);
            Check(!r.Success && r.Code == ResultCode.LimitReached, "full storage rejected");
            Check(MarketplaceService.ConsumeEquipment(save, "frag_grenade").Success, "consume ok");
            Equal(5, MarketplaceService.GetEquipmentCount(save, "frag_grenade"), "count reduced");
            Check(MarketplaceService.EquipEquipment(save, 0, "emp_grenade", catalog).Success, "equip emp to slot 0");
            Equal("emp_grenade", save.Loadout.EquipmentSlots[0], "slot 0 updated");
            Equal("", save.Loadout.EquipmentSlots[1], "duplicate slot cleared");
            Check(!MarketplaceService.EquipEquipment(save, 0, "nope", catalog).Success, "unknown equipment rejected");
            Check(!MarketplaceService.EquipEquipment(save, 9, "emp_grenade", catalog).Success, "bad slot rejected");

            // Empty stack blocks consume and equip.
            var save2 = NewSave(catalog);
            for (int i = 0; i < 3; i++) MarketplaceService.ConsumeEquipment(save2, "frag_grenade");
            Check(!MarketplaceService.ConsumeEquipment(save2, "frag_grenade").Success, "consume fails when empty");
            Check(MarketplaceService.EquipEquipment(save2, 0, "frag_grenade", catalog).Success == false, "cannot slot empty item");
        }

        private static void CaseOddsTests()
        {
            var catalog = GameDefaults.CreateCatalog();
            foreach (var def in catalog.Cases)
            {
                Equal(100, def.TotalWeight, def.Id + " weights sum to 100");
                var odds = CaseService.GetOdds(def, catalog);
                float sum = 0f;
                foreach (var o in odds) sum += o.Probability;
                Check(Math.Abs(sum - 1f) < 0.0001f, def.Id + " probabilities sum to 1");
                foreach (var o in odds) Check(o.Probability > 0f && !string.IsNullOrEmpty(o.Label) && !string.IsNullOrEmpty(o.Description), def.Id + " odds entry complete");
            }
            var standard = catalog.FindCase(GameDefaults.StandardCaseId);
            Equal(10, standard.Entries[0].Weight, "standard nothing 10%");
            Equal(CaseOutcomeType.Xp, standard.Entries[1].Outcome, "standard xp second");
            Equal(35, standard.Entries[1].Weight, "standard xp 35%");
            Equal(35, standard.Entries[2].Weight, "standard coins 35%");
            Equal(15, standard.Entries[3].Weight, "standard weapon 15%");
            Equal(5, standard.Entries[4].Weight, "standard rare 5%");
            Equal(CaseOutcomeType.RareWeaponUnlock, standard.Entries[4].Outcome, "standard rare slot");
            // Every pool tier referenced by a case has weapons.
            foreach (var def in catalog.Cases)
            {
                foreach (var entry in def.Entries)
                {
                    if (entry.Outcome == CaseOutcomeType.WeaponUnlock || entry.Outcome == CaseOutcomeType.RareWeaponUnlock)
                        Check(catalog.WeaponsInPool(entry.PoolTier).Count > 0, def.Id + " pool tier " + entry.PoolTier + " not empty");
                }
            }
        }

        private static void CaseOpeningRules()
        {
            var catalog = GameDefaults.CreateCatalog();
            var rng = new XorShiftRng(12345);
            var save = NewSave(catalog);

            var empty = CaseService.OpenCase(save, GameDefaults.StandardCaseId, rng, catalog, Now);
            Check(!empty.Success && empty.Code == ResultCode.Empty, "cannot open without owning a case");

            Check(CaseService.AddCase(save, GameDefaults.StandardCaseId, 1, "c:first", catalog).Success, "first add with event");
            Check(!CaseService.AddCase(save, GameDefaults.StandardCaseId, 1, "c:first", catalog).Success, "duplicate AddCase rejected");
            Equal(1, CaseService.GetCaseCount(save, GameDefaults.StandardCaseId), "case count unchanged by duplicate");

            var opened = CaseService.OpenCase(save, GameDefaults.StandardCaseId, rng, catalog, Now, "open-1");
            Check(opened.Success, "case opens");
            Equal(0, CaseService.GetCaseCount(save, GameDefaults.StandardCaseId), "case consumed");
            Equal(1, save.Cases.History.Count, "history entry added");
            Equal(1, save.Stats.CasesOpened, "cases opened stat");
            Check(opened.Entry != null && !string.IsNullOrEmpty(opened.Entry.RewardDescription), "reward description present");
            Check(!CaseService.OpenCase(save, GameDefaults.StandardCaseId, rng, catalog, Now, "open-2").Success, "no second open without case");

            // Duplicate open id is rejected even when a case is available.
            CaseService.AddCase(save, GameDefaults.StandardCaseId, 1, "", catalog);
            var dup = CaseService.OpenCase(save, GameDefaults.StandardCaseId, rng, catalog, Now, "open-1");
            Check(!dup.Success && dup.Code == ResultCode.Duplicate, "duplicate open id rejected");
            Equal(1, CaseService.GetCaseCount(save, GameDefaults.StandardCaseId), "case not consumed by rejected open");

            // Exactly one outcome per open: total gain is one of XP, coins, weapon or nothing.
            var rng2 = new XorShiftRng(777);
            var def = catalog.FindCase(GameDefaults.StandardCaseId);
            for (int i = 0; i < 300; i++)
            {
                CaseService.AddCase(save, GameDefaults.StandardCaseId, 1, "", catalog);
                long coinsBefore = save.Wallet.Coins;
                long xpBefore = save.Profile.TotalXp;
                int weaponsBefore = save.Inventory.OwnedWeapons.Count;
                var res = CaseService.OpenCase(save, GameDefaults.StandardCaseId, rng2, catalog, Now + i);
                Check(res.Success, "loop open ok");
                long coinGain = save.Wallet.Coins - coinsBefore;
                long xpGain = save.Profile.TotalXp - xpBefore;
                switch (res.Entry.Outcome)
                {
                    case CaseOutcomeType.Nothing:
                        Check(coinGain == 0 && xpGain == 0 && save.Inventory.OwnedWeapons.Count == weaponsBefore, "nothing gives nothing");
                        break;
                    case CaseOutcomeType.Xp:
                        Check(xpGain == res.Entry.Xp && xpGain >= 50 && xpGain <= 150, "xp outcome in range");
                        break;
                    case CaseOutcomeType.Coins:
                        Check(res.Entry.Coins >= 40 && res.Entry.Coins <= 120, "coin outcome in range");
                        Check(coinGain >= res.Entry.Coins, "coins credited");
                        break;
                    case CaseOutcomeType.WeaponUnlock:
                    case CaseOutcomeType.RareWeaponUnlock:
                        if (res.Entry.WasDuplicate)
                        {
                            Check(res.DuplicateConverted && res.CompensationCoins > 0, "duplicate converted");
                            Check(save.Inventory.OwnedWeapons.Count == weaponsBefore, "no duplicate weapon added");
                            Check(coinGain >= res.CompensationCoins, "compensation credited");
                        }
                        else
                        {
                            Check(!string.IsNullOrEmpty(res.WeaponUnlocked) && save.Inventory.OwnedWeapons.Contains(res.WeaponUnlocked), "weapon unlocked");
                            Equal(weaponsBefore + 1, save.Inventory.OwnedWeapons.Count, "no duplicate weapon entry");
                        }
                        break;
                }
            }
            // Make sure duplicate weapon compensation path ran at least once in this loop.
            bool sawDuplicate = false;
            for (int i = 0; i < save.Cases.History.Count; i++) if (save.Cases.History[i].WasDuplicate) sawDuplicate = true;
            Check(sawDuplicate, "duplicate compensation observed");
            // No weapon id appears twice in owned list.
            var ownedSet = new HashSet<string>(save.Inventory.OwnedWeapons);
            Equal(ownedSet.Count, save.Inventory.OwnedWeapons.Count, "owned weapons unique");
        }

        private static void CaseDistribution()
        {
            var catalog = GameDefaults.CreateCatalog();
            var def = catalog.FindCase(GameDefaults.StandardCaseId);
            Equal(10, def.Entries[0].Weight, "standard nothing weight");
            var rng = new XorShiftRng(20261221);
            const int trials = 40000;
            int[] counts = new int[5];
            for (int i = 0; i < trials; i++)
            {
                int outcome = RollFromTable(def, rng);
                counts[outcome]++;
            }
            double[] expected = { 0.10, 0.35, 0.35, 0.15, 0.05 };
            for (int i = 0; i < 5; i++)
            {
                double actual = (double)counts[i] / trials;
                double diff = Math.Abs(actual - expected[i]);
                Check(diff < 0.012, "outcome " + (CaseOutcomeType)i + " observed " + actual.ToString("0.000") + " expected " + expected[i].ToString("0.000"));
            }
            Equal(trials, counts[0] + counts[1] + counts[2] + counts[3] + counts[4], "every roll gave one outcome");
        }

        private static int RollFromTable(CaseDef def, IRandomSource rng)
        {
            int total = def.TotalWeight;
            double roll = rng.NextDouble() * total;
            double cumulative = 0;
            for (int i = 0; i < def.Entries.Count; i++)
            {
                cumulative += def.Entries[i].Weight;
                if (roll < cumulative) return (int)def.Entries[i].Outcome;
            }
            return (int)def.Entries[def.Entries.Count - 1].Outcome;
        }

        private static MatchResultInput EliminationInput(string id, int elims, bool won, float duration = 180f)
        {
            return new MatchResultInput
            {
                MatchId = id, Mode = GameMode.Elimination, Difficulty = 0, Completed = true, Won = won,
                Eliminations = elims, Deaths = won ? 0 : 1, WavesCleared = 5, DurationSeconds = duration, Score = elims * 50
            };
        }

        private static void MatchRewardTests()
        {
            var catalog = GameDefaults.CreateCatalog();
            var config = catalog.Config;
            var save = NewSave(catalog);
            long coinsBefore = save.Wallet.Coins;

            var input = EliminationInput("match-1", 14, true);
            var reward = RewardCalculator.Calculate(input, catalog, save);
            Check(reward.Eligible, "standard match eligible");
            Equal(50 + 75 + 14 * 5 + 5 * 20, reward.TotalCoins, "coin total matches configured values");
            Equal(100 + 150 + 14 * 20 + 5 * 40, reward.TotalXp, "xp total matches configured values");
            Equal(1, reward.Cases.Count, "one case awarded");
            Equal(GameDefaults.StandardCaseId, reward.Cases[0].CaseId, "standard case awarded");

            var claim = RewardService.ClaimMatchRewards(save, input, catalog, Now);
            Check(claim.Success, "claim ok: " + claim.Message);
            // Wallet also receives level-up milestone coins and achievement rewards during the same claim.
            int milestoneAndAchievementCoins = 0;
            for (int i = 0; i < claim.LevelUps.Count; i++) milestoneAndAchievementCoins += claim.LevelUps[i].CoinsAwarded;
            milestoneAndAchievementCoins += claim.AchievementCoins;
            Check(claim.LevelUps.Count == 2, "two level ups from first match xp");
            Check(milestoneAndAchievementCoins > 0, "milestones/achievements paid");
            Equal(coinsBefore + reward.TotalCoins + milestoneAndAchievementCoins, save.Wallet.Coins, "coins credited");
            Equal(reward.TotalXp, save.Profile.TotalXp, "xp credited");
            Equal(1, CaseService.GetCaseCount(save, GameDefaults.StandardCaseId), "case in inventory");
            Equal(1, save.Stats.MatchesPlayed, "matches played");
            Equal(1, save.Stats.Wins, "wins");
            Equal(14, save.Stats.Eliminations, "eliminations");
            Equal(1, save.MatchHistory.Count, "history recorded");
            long coinsAfterFirstClaim = save.Wallet.Coins;

            var again = RewardService.ClaimMatchRewards(save, input, catalog, Now);
            Check(!again.Success && again.Code == ResultCode.Duplicate, "duplicate claim blocked");
            Equal(coinsAfterFirstClaim, save.Wallet.Coins, "coins unchanged after duplicate claim");
            Equal(1, save.Stats.MatchesPlayed, "stats not double counted");

            // Loss still pays match-complete and eliminations, but no win bonus.
            var loss = EliminationInput("match-2", 6, false);
            var lossClaim = RewardService.ClaimMatchRewards(save, loss, catalog, Now);
            Check(lossClaim.Success, "loss claimed");
            Equal(50 + 6 * 5 + 5 * 20, lossClaim.Reward.TotalCoins, "loss reward total");
            Equal(1, save.Stats.Wins, "wins unchanged on loss");
            Equal(1, save.Stats.Losses, "loss counted");

            // Too short to pay.
            var shortMatch = EliminationInput("match-3", 10, true, 5f);
            var shortClaim = RewardService.ClaimMatchRewards(save, shortMatch, catalog, Now);
            Check(shortClaim.Success && !shortClaim.Reward.Eligible, "short match recorded but not eligible");
            Equal(0, shortClaim.Reward.TotalCoins, "short match pays nothing");
            Equal(3, save.Stats.MatchesPlayed, "short match still counted as played");
            Check(!RewardCalculator.Calculate(shortMatch, catalog, save).Eligible, "cannot re-claim short match");

            // Incomplete match pays nothing and is not eligible.
            var incomplete = EliminationInput("match-4", 10, false);
            incomplete.Completed = false;
            var incReward = RewardCalculator.Calculate(incomplete, catalog, save);
            Check(!incReward.Eligible, "incomplete match ineligible");
        }

        private static void RewardCapTests()
        {
            var catalog = GameDefaults.CreateCatalog();
            var config = catalog.Config;
            var save = NewSave(catalog);

            var huge = new MatchResultInput
            {
                MatchId = "match-huge", Mode = GameMode.Survival, Difficulty = 2, Completed = true, Won = false,
                Eliminations = 500, WavesCleared = 200, DurationSeconds = 3600f, Score = 99999
            };
            var reward = RewardCalculator.Calculate(huge, catalog, save);
            float coinMult = config.DifficultyCoinMultipliers[2];
            Equal(config.MaxCoinsPerMatch, reward.TotalCoins, "coins capped");
            Equal(config.MaxXpPerMatch, reward.TotalXp, "xp capped");
            // 500 eliminations: only MaxPaidEliminationsPerMatch count (then the difficulty multiplier applies).
            bool foundElimLine = false;
            foreach (var line in reward.Lines)
            {
                if (line.Label.StartsWith("Eliminations"))
                {
                    foundElimLine = true;
                    Check(line.Coins == (int)Math.Round(config.MaxPaidEliminationsPerMatch * config.BotEliminationCoins * coinMult, MidpointRounding.AwayFromZero), "elimination coins capped");
                }
                if (line.Label.StartsWith("Waves"))
                    Check(line.Coins == (int)Math.Round(config.MaxPaidWavesPerMatch * config.WaveSurvivedCoins * coinMult, MidpointRounding.AwayFromZero), "wave coins capped");
            }
            Check(foundElimLine, "elimination line exists");
            Check(reward.Lines[0].Coins == 75, "match complete line scaled by elite difficulty");
            var claim = RewardService.ClaimMatchRewards(save, huge, catalog, Now);
            Check(claim.Success, "huge match claimed");
            int extraCoins = 0;
            for (int i = 0; i < claim.LevelUps.Count; i++) extraCoins += claim.LevelUps[i].CoinsAwarded;
            extraCoins += claim.AchievementCoins;
            Equal((long)(config.StartingCoins + config.MaxCoinsPerMatch + extraCoins), save.Wallet.Coins, "granted coins equal cap plus milestones");
            // Transaction coin sums must also respect the cap.
            long incomeFromMatch = 0;
            for (int i = 0; i < save.Transactions.Count; i++)
            {
                if (save.Transactions[i].Type == TransactionType.MatchComplete || save.Transactions[i].Type == TransactionType.BotElimination || save.Transactions[i].Type == TransactionType.WaveSurvived)
                    incomeFromMatch += save.Transactions[i].Amount;
            }
            Equal((long)config.MaxCoinsPerMatch, incomeFromMatch, "capped transactions sum to cap");

            // Difficulty multiplier increases payout but never breaks the cap.
            var veteran = new MatchResultInput
            {
                MatchId = "match-vet", Mode = GameMode.Elimination, Difficulty = 1, Completed = true, Won = true,
                Eliminations = 10, WavesCleared = 3, DurationSeconds = 120f, Score = 500
            };
            var vetReward = RewardCalculator.Calculate(veteran, catalog, save);
            Check(vetReward.TotalCoins > 0 && vetReward.TotalCoins <= config.MaxCoinsPerMatch, "difficulty multiplier applied within cap");
            // Base 50 + 75 + 50 + 60 = 235 at 1.25x, rounded per line: 63 + 94 + 63 + 75.
            Equal(295, vetReward.TotalCoins, "veteran reward calculation");
        }

        private static void TrainingRewardTests()
        {
            var catalog = GameDefaults.CreateCatalog();
            var save = NewSave(catalog);
            var training = new MatchResultInput
            {
                MatchId = "training-1", Mode = GameMode.Training, Difficulty = 0, Completed = true, Won = false,
                Eliminations = 50, DurationSeconds = 90f, Score = 2500
            };
            var reward = RewardCalculator.Calculate(training, catalog, save);
            Check(reward.Eligible, "training eligible");
            Equal(0, reward.TotalCoins, "training pays no coins");
            Equal(catalog.Config.TrainingMaxPaidEliminations * catalog.Config.TrainingXpPerElimination + catalog.Config.TrainingXpOnComplete, reward.TotalXp, "training xp is capped");
            Equal(0, reward.Cases.Count, "training gives no case");
            var claim = RewardService.ClaimMatchRewards(save, training, catalog, Now);
            Check(claim.Success, "training claimed");
            Equal(0, save.Stats.Wins, "training is not a win");
            Equal(0, save.Stats.Losses, "training is not a loss");
            Equal(1, save.Stats.MatchesPlayed, "training counts as played");
            Equal(0, CaseService.GetCaseCount(save, GameDefaults.StandardCaseId), "no case from training");
        }

        private static void AchievementTests()
        {
            var catalog = GameDefaults.CreateCatalog();
            var save = NewSave(catalog);
            long coinsBefore = save.Wallet.Coins;
            RewardService.ClaimMatchRewards(save, EliminationInput("ach-match-1", 1, true), catalog, Now);
            Check(AchievementService.IsUnlocked(save, "ach_first_blood"), "first blood unlocked");
            Check(save.Wallet.Coins >= coinsBefore + 25, "first blood coins paid");
            long coinsAfter = save.Wallet.Coins;

            // Re-evaluating must not pay again.
            var refresh = AchievementService.Refresh(save, catalog, Now);
            bool repaid = false;
            foreach (var def in refresh.NewlyUnlocked) if (def.Id == "ach_first_blood") repaid = true;
            Check(!repaid, "achievement not paid twice");
            Equal(coinsAfter, save.Wallet.Coins, "no extra coins on refresh");

            var state = AchievementService.GetState(save, "ach_first_blood");
            Check(state != null && state.Unlocked && state.Progress >= 1f, "achievement progress stored");
            var locked = AchievementService.GetState(save, "ach_exterminator");
            Check(locked != null && !locked.Unlocked, "locked achievement remains locked");
            Check(locked.Progress == 1f, "progress tracked for locked achievement");
        }

        private static void DailyChallengeTests()
        {
            var catalog = GameDefaults.CreateCatalog();
            var save = NewSave(catalog);
            Check(DailyChallengeService.EnsureToday(save, catalog, Now), "first roll happens");
            Check(!DailyChallengeService.EnsureToday(save, catalog, Now + 3600), "same day does not reroll");
            string dayKey = DailyChallengeService.DateKey(Now);
            Equal(dayKey, save.DailyChallenge.DateKey, "date key stored");
            var def = DailyChallengeService.GetTodayDef(save, catalog);
            Check(def != null, "challenge def found");
            Equal(def.Id, save.DailyChallenge.ChallengeId, "challenge id stored");
            Check(!DailyChallengeService.CanClaim(save, catalog, Now), "cannot claim before completion");
            var early = DailyChallengeService.TryClaim(save, catalog, Now);
            Check(!early.Success, "early claim rejected");

            // Complete today's challenge directly.
            save.DailyChallenge.Progress = save.DailyChallenge.Goal;
            long coinsBefore = save.Wallet.Coins;
            long xpBefore = save.Profile.TotalXp;
            var claim = DailyChallengeService.TryClaim(save, catalog, Now);
            Check(claim.Success, "claim succeeds: " + claim.Message);
            Check(save.Wallet.Coins >= coinsBefore + catalog.Config.DailyChallengeCoins, "daily coins paid");
            Check(save.Profile.TotalXp == xpBefore + catalog.Config.DailyChallengeXp, "daily xp paid");
            Check(save.DailyChallenge.Claimed, "marked claimed");
            var second = DailyChallengeService.TryClaim(save, catalog, Now);
            Check(!second.Success && second.Code == ResultCode.Duplicate, "second claim blocked");

            // Next day rolls a new challenge with reset progress.
            long tomorrow = Now + 86400;
            Check(DailyChallengeService.EnsureToday(save, catalog, tomorrow), "next day rerolls");
            Equal(DailyChallengeService.DateKey(tomorrow), save.DailyChallenge.DateKey, "new date key");
            Equal(0f, save.DailyChallenge.Progress, "progress reset");
            Check(!save.DailyChallenge.Claimed, "claim flag reset");

            // Same date always produces the same challenge.
            var saveA = NewSave(catalog);
            var saveB = NewSave(catalog);
            DailyChallengeService.EnsureToday(saveA, catalog, Now);
            DailyChallengeService.EnsureToday(saveB, catalog, Now + 7200);
            Equal(saveA.DailyChallenge.ChallengeId, saveB.DailyChallenge.ChallengeId, "deterministic daily roll");
        }

        private static void CombatMathTests()
        {
            var catalog = GameDefaults.CreateCatalog();
            var ar = catalog.FindWeapon("ar_vanguard");
            Check(Math.Abs(CombatMath.EffectiveDamage(ar, 10f) - ar.Damage) < 0.001f, "no falloff inside start range");
            float mid = CombatMath.EffectiveDamage(ar, (ar.FalloffStart + ar.Range) * 0.5f);
            Check(mid < ar.Damage && mid > ar.Damage * ar.MinDamageMultiplier, "falloff reduces damage gradually");
            Check(Math.Abs(CombatMath.EffectiveDamage(ar, ar.Range) - ar.Damage * ar.MinDamageMultiplier) < 0.01f, "min damage at max range");
            Check(CombatMath.EffectiveDamage(ar, ar.Range + 1f) == 0f, "zero beyond max range");

            Check(CombatMath.EnemyHealthMultiplier(1) == 1f, "wave 1 health mult 1");
            Check(CombatMath.EnemyHealthMultiplier(10) > CombatMath.EnemyHealthMultiplier(5), "health scales with wave");
            Check(CombatMath.EnemyHealthMultiplier(500) <= 4f, "health scaling capped");
            Check(CombatMath.EnemyDamageMultiplier(500) <= 2.5f, "damage scaling capped");

            for (int wave = 1; wave <= 30; wave++)
            {
                var survival = CombatMath.BuildWave(GameMode.Survival, wave);
                Check(survival.Count > 0 && survival.Count <= CombatMath.MaxEnemiesPerWave, "survival wave " + wave + " size");
                var rusher = CombatMath.BuildWave(GameMode.DroneSurvival, wave);
                Check(rusher.Count > 0 && rusher.Count <= CombatMath.MaxEnemiesPerWave, "rusher wave " + wave + " size");
            }
            var elim5 = CombatMath.BuildWave(GameMode.Elimination, 5);
            Check(elim5.Contains(EnemyType.EliteDrone), "elimination wave 5 has elite");
            Equal(5, CombatMath.BuildWave(GameMode.Elimination, 4).Count, "elimination wave 4 size");
            Equal(0, CombatMath.BuildWave(GameMode.FreeForAll, 1).Count, "pvp modes spawn no AI wave");

            var scout = catalog.FindEnemy("scout_drone");
            float scaled = CombatMath.ScaledEnemyHealth(scout, 10, 2, catalog.Config);
            Check(scaled > scout.MaxHealth, "scaled enemy health increases");
            Check(scout.Damage > 0 && scout.MoveSpeed > 0, "enemy defs valid");
            foreach (var w in catalog.Weapons)
            {
                Check(w.MagazineSize > 0 && w.Damage > 0 && w.FireRate > 0 && w.Range > 0, w.Id + " stats valid");
                Check(w.ReloadTime > 0 && w.ReserveAmmo >= 0, w.Id + " reload/ammo valid");
            }
            // Every weapon is obtainable: free, purchasable, or in a case pool.
            foreach (var w in catalog.Weapons)
            {
                bool obtainable = w.Price == 0 || w.Price > 0 || w.CasePoolTier > 0;
                Check(obtainable, w.Id + " obtainable");
                if (w.Price > 0) Check(w.UnlockLevel >= 1 && w.UnlockLevel <= catalog.Config.MaxLevel, w.Id + " unlock level in range");
            }
            Equal(14, catalog.Weapons.Count, "weapon count");
            Equal(6, catalog.Equipment.Count, "equipment count");
            Equal(8, catalog.Enemies.Count, "enemy count");
        }

        private static void ZombieHordeTests()
        {
            var catalog = GameDefaults.CreateCatalog();
            var config = catalog.Config;

            // Catalog: one zombie def for each zombie enemy type.
            string[] zombieIds = { "zombie_walker", "zombie_runner", "zombie_brute", "zombie_spitter" };
            EnemyType[] zombieTypes = { EnemyType.ZombieWalker, EnemyType.ZombieRunner, EnemyType.ZombieBrute, EnemyType.ZombieSpitter };
            for (int i = 0; i < zombieIds.Length; i++)
            {
                EnemyDef z = catalog.FindEnemy(zombieIds[i]);
                Check(z != null, zombieIds[i] + " exists");
                if (z == null) continue;
                Check(z.Type == zombieTypes[i], zombieIds[i] + " type");
                Check(CombatMath.IsZombieType(z.Type), zombieIds[i] + " is a zombie type");
                Check(!string.IsNullOrEmpty(z.DisplayName), zombieIds[i] + " has a crosshair label name");
                Check(z.MaxHealth > 0f && z.MoveSpeed > 0f && z.Damage > 0f && z.Radius > 0f, zombieIds[i] + " stats valid");
                Check(z.HoverHeight >= 0.8f && z.HoverHeight <= 1.4f, zombieIds[i] + " body centre at torso height");
                Check(z.MeleeRange > 1f && z.MeleeRange < 2.5f, zombieIds[i] + " melee range valid");
            }
            EnemyDef walker = catalog.FindEnemy("zombie_walker");
            EnemyDef runner = catalog.FindEnemy("zombie_runner");
            EnemyDef brute = catalog.FindEnemy("zombie_brute");
            EnemyDef spitter = catalog.FindEnemy("zombie_spitter");
            Check(!CombatMath.IsZombieType(EnemyType.ScoutDrone) && !CombatMath.IsZombieType(EnemyType.EliteDrone), "drones are not zombies");
            if (walker != null && runner != null && brute != null && spitter != null)
            {
                Check(runner.MoveSpeed > walker.MoveSpeed, "runner is faster than walker");
                Check(brute.MaxHealth > walker.MaxHealth && brute.Damage > walker.Damage, "brute is tougher and hits harder");
                Check(spitter.AttackRange > walker.MeleeRange && spitter.ProjectileSpeed > 0f, "spitter attacks from range");
            }

            // Mode rules: Zombie Horde is co-op, endless, has no round timer and holds 4 players.
            Check(GameModeRules.IsCoop(GameMode.CoopZombieHorde), "horde is co-op");
            Check(GameModeRules.IsMultiplayer(GameMode.CoopZombieHorde), "horde is multiplayer");
            Check(!GameModeRules.IsPvp(GameMode.CoopZombieHorde), "horde is not pvp");
            Check(GameModeRules.IsEndless(GameMode.CoopZombieHorde), "horde is endless");
            Check(!GameModeRules.UsesTeams(GameMode.CoopZombieHorde), "horde has no teams");
            Check(!GameModeRules.HasRoundTimer(GameMode.CoopZombieHorde), "horde has no time limit");
            Check(!GameModeRules.IsEndless(GameMode.CoopZombieSurvival), "zombie survival is not endless");
            Equal(4, GameModeRules.MaxPlayers(GameMode.CoopZombieHorde), "horde room holds 4 players");
            Equal(8, GameModeRules.MaxPlayers(GameMode.TeamDeathmatch), "tdm room holds 8");
            Equal(8, GameModeRules.MaxPlayers(GameMode.FreeForAll), "ffa room holds 8");
            Equal(8, GameModeRules.MaxPlayers(GameMode.CaptureTheZone), "zone room holds 8");
            Equal(8, GameModeRules.MaxPlayers(GameMode.CoopZombieSurvival), "zombie survival room holds 8");
            Equal(8, GameModeRules.MaxPlayers(GameMode.CoopMission), "coop mission room holds 8");
            Check(RewardCalculator.IsMultiplayerMode(GameMode.CoopZombieHorde), "horde counts as multiplayer for rewards");
            Check(RewardCalculator.IsSurvivalMode(GameMode.CoopZombieHorde), "horde counts as survival for best level stats");
            Check(!RewardCalculator.IsMultiplayerMode(GameMode.Survival), "solo survival is not multiplayer");

            // Every level has only zombies, grows in size, and unlocks stronger zombie types.
            int previousCount = 0;
            for (int wave = 1; wave <= 40; wave++)
            {
                var waveList = CombatMath.BuildWave(GameMode.CoopZombieHorde, wave);
                Equal(CombatMath.ZombieHordeCount(wave), waveList.Count, "horde level " + wave + " size");
                bool onlyZombies = true;
                for (int i = 0; i < waveList.Count; i++) if (!CombatMath.IsZombieType(waveList[i])) onlyZombies = false;
                Check(onlyZombies, "horde level " + wave + " has only zombies");
                Check(waveList.Count >= previousCount, "horde level " + wave + " is not smaller than the last");
                previousCount = waveList.Count;
            }
            var w1 = CombatMath.BuildWave(GameMode.CoopZombieHorde, 1);
            Check(w1.Contains(EnemyType.ZombieWalker), "level 1 has walkers");
            Check(!w1.Contains(EnemyType.ZombieRunner) && !w1.Contains(EnemyType.ZombieSpitter) && !w1.Contains(EnemyType.ZombieBrute), "level 1 has only walkers");
            Check(CombatMath.BuildWave(GameMode.CoopZombieHorde, 2).Contains(EnemyType.ZombieRunner), "level 2 adds runners");
            Check(CombatMath.BuildWave(GameMode.CoopZombieHorde, 3).Contains(EnemyType.ZombieSpitter), "level 3 adds spitters");
            Check(CombatMath.BuildWave(GameMode.CoopZombieHorde, 5).Contains(EnemyType.ZombieBrute), "level 5 adds brutes");
            Check(CombatMath.ZombieHordeCount(10) > CombatMath.ZombieHordeCount(5), "more zombies at level 10 than level 5");
            Check(CombatMath.ZombieHordeCount(20) > CombatMath.ZombieHordeCount(10), "more zombies at level 20 than level 10");
            Check(CombatMath.ZombieHordeCount(500) > CombatMath.ZombieHordeCount(25), "level size keeps growing up to the cap");
            Equal(CombatMath.MaxZombieHordePerWave, CombatMath.ZombieHordeCount(500), "level size cap");
            Check(CombatMath.ZombieHordeCount(0) == CombatMath.ZombieHordeCount(1), "level below 1 is treated as level 1");

            // Endless difficulty: health and damage grow with no cap; speed grows to a playable limit.
            if (walker != null)
            {
                int[] levels = { 1, 2, 5, 10, 25, 50, 100, 250 };
                float prevHealth = 0f, prevDamage = 0f, prevSpeed = 0f;
                for (int i = 0; i < levels.Length; i++)
                {
                    int lv = levels[i];
                    float hp = CombatMath.HordeScaledHealth(walker, lv, 1, config);
                    float dmg = CombatMath.HordeScaledDamage(walker, lv, 1, config);
                    float spd = CombatMath.HordeScaledSpeed(walker, lv);
                    Check(hp > prevHealth, "zombie health grows at level " + lv);
                    Check(dmg > prevDamage, "zombie damage grows at level " + lv);
                    Check(spd >= prevSpeed, "zombie speed does not drop at level " + lv);
                    prevHealth = hp; prevDamage = dmg; prevSpeed = spd;
                }
                Check(Math.Abs(CombatMath.HordeScaledHealth(walker, 1, 1, config) - walker.MaxHealth) < 0.05f, "level 1 health is the base health on Veteran");
                Check(CombatMath.HordeHealthMultiplier(200) > CombatMath.HordeHealthMultiplier(100), "health scaling never caps");
                Check(CombatMath.HordeDamageMultiplier(200) > CombatMath.HordeDamageMultiplier(100), "damage scaling never caps");
                Check(CombatMath.HordeSpeedMultiplier(500) <= 2.25f + 0.0001f, "speed scaling has a playable limit");
                Check(CombatMath.HordeSpeedMultiplier(2) > CombatMath.HordeSpeedMultiplier(1), "zombies get faster after level 1");
                Check(CombatMath.HordeScaledHealth(walker, 10, 2, config) > CombatMath.HordeScaledHealth(walker, 10, 0, config), "difficulty adds health in horde");
                Check(CombatMath.HordeScaledDamage(walker, 10, 2, config) > CombatMath.HordeScaledDamage(walker, 10, 0, config), "difficulty adds damage in horde");
            }

            // Rewards: an endless run ends as a loss, pays for waves and eliminations and stores the best level.
            var save = NewSave(catalog);
            var run = new MatchResultInput
            {
                MatchId = "horde-1", Mode = GameMode.CoopZombieHorde, Difficulty = 0, Completed = true, Won = false,
                Eliminations = 30, Deaths = 1, WavesCleared = 7, DurationSeconds = 300f, Score = 2600
            };
            var claim = RewardService.ClaimMatchRewards(save, run, catalog, Now);
            Check(claim.Success, "horde rewards claimed: " + claim.Message);
            Check(claim.Reward.Eligible, "horde run is eligible for rewards");
            Equal(50 + 30 * 5 + 7 * 20, claim.Reward.TotalCoins, "horde reward total");
            bool hasWinLine = false;
            for (int i = 0; i < claim.Reward.Lines.Count; i++) if (claim.Reward.Lines[i].TxType == TransactionType.MatchWin) hasWinLine = true;
            Check(!hasWinLine, "endless run has no victory bonus");
            Equal(7, save.Stats.BestSurvivalWave, "horde best level saved as best survival wave");
            Equal(1, save.Stats.MultiplayerMatches, "horde run counts as multiplayer");
            var again = RewardService.ClaimMatchRewards(save, run, catalog, Now);
            Check(!again.Success && again.Code == ResultCode.Duplicate, "horde rewards cannot be claimed twice");
        }

        private static void SoloZombieHordeTests()
        {
            var catalog = GameDefaults.CreateCatalog();
            var config = catalog.Config;

            // Mode rules: solo, endless, no time limit, one player.
            Check(!GameModeRules.IsMultiplayer(GameMode.SoloZombieHorde), "solo horde is not multiplayer");
            Check(!GameModeRules.IsCoop(GameMode.SoloZombieHorde), "solo horde is not co-op");
            Check(!GameModeRules.IsPvp(GameMode.SoloZombieHorde), "solo horde is not pvp");
            Check(!GameModeRules.UsesTeams(GameMode.SoloZombieHorde), "solo horde has no teams");
            Check(GameModeRules.IsEndless(GameMode.SoloZombieHorde), "solo horde is endless");
            Check(GameModeRules.IsEndless(GameMode.CoopZombieHorde), "co-op horde is still endless");
            Check(!GameModeRules.IsEndless(GameMode.CoopZombieSurvival), "co-op zombie survival is not endless");
            Check(!GameModeRules.IsEndless(GameMode.Survival), "solo drone survival is not an endless horde");
            Check(!GameModeRules.HasRoundTimer(GameMode.SoloZombieHorde), "solo horde has no time limit");
            Equal(1, GameModeRules.MaxPlayers(GameMode.SoloZombieHorde), "solo horde is one player");

            // Same level builder as the co-op horde: same composition at every level, only zombies.
            bool sameWaves = true, onlyZombies = true;
            for (int wave = 1; wave <= 60; wave++)
            {
                var solo = CombatMath.BuildWave(GameMode.SoloZombieHorde, wave);
                var coop = CombatMath.BuildWave(GameMode.CoopZombieHorde, wave);
                if (solo.Count != coop.Count || solo.Count != CombatMath.ZombieHordeCount(wave)) sameWaves = false;
                for (int i = 0; i < solo.Count; i++)
                {
                    if (!CombatMath.IsZombieType(solo[i])) onlyZombies = false;
                    if (i >= coop.Count || solo[i] != coop[i]) sameWaves = false;
                }
            }
            Check(sameWaves, "solo horde uses the same level builder as co-op horde for levels 1-60");
            Check(onlyZombies, "solo horde levels have only zombies");
            var s1 = CombatMath.BuildWave(GameMode.SoloZombieHorde, 1);
            bool onlyWalkers = s1.Count == 7;
            for (int i = 0; i < s1.Count; i++) if (s1[i] != EnemyType.ZombieWalker) onlyWalkers = false;
            Check(onlyWalkers, "solo horde level 1 is 7 walkers");
            Check(CombatMath.BuildWave(GameMode.SoloZombieHorde, 2).Contains(EnemyType.ZombieRunner), "solo horde level 2 adds runners");
            Check(CombatMath.BuildWave(GameMode.SoloZombieHorde, 3).Contains(EnemyType.ZombieSpitter), "solo horde level 3 adds spitters");
            Check(CombatMath.BuildWave(GameMode.SoloZombieHorde, 5).Contains(EnemyType.ZombieBrute), "solo horde level 5 adds brutes");
            Equal(CombatMath.MaxZombieHordePerWave, CombatMath.BuildWave(GameMode.SoloZombieHorde, 500).Count, "solo horde level size cap");

            // Same scaling as co-op horde, with difficulty applied.
            EnemyDef walker = catalog.FindEnemy("zombie_walker");
            EnemyDef spitter = catalog.FindEnemy("zombie_spitter");
            if (walker != null && spitter != null)
            {
                Check(Math.Abs(CombatMath.HordeScaledHealth(walker, 1, 1, config) - walker.MaxHealth) < 0.05f, "solo horde level 1 health is the base health on Veteran");
                Check(CombatMath.HordeScaledHealth(walker, 20, 1, config) > CombatMath.HordeScaledHealth(walker, 10, 1, config), "solo horde health grows every level");
                Check(CombatMath.HordeScaledDamage(walker, 40, 1, config) > CombatMath.HordeScaledDamage(walker, 20, 1, config), "solo horde damage keeps growing");
                Check(CombatMath.HordeScaledSpeed(walker, 30) >= CombatMath.HordeScaledSpeed(walker, 1), "solo horde speed does not drop");
                Check(CombatMath.HordeSpeedMultiplier(500) <= 2.25f + 0.0001f, "solo horde speed limit");
                // Zombie hit sphere covers the tall body around the torso centre; drones keep their own radius.
                float zombieRadius = CombatMath.EnemyHitRadius(walker);
                Check(zombieRadius >= walker.HoverHeight * 0.9f - 0.0001f, "walker hit sphere covers torso and head");
                Check(zombieRadius > walker.Radius * 1.3f, "walker hit sphere is larger than a drone-style sphere");
                Check(CombatMath.EnemyHitRadius(spitter) >= spitter.HoverHeight * 0.9f - 0.0001f, "spitter hit sphere covers torso and head");
                EnemyDef scout = catalog.FindEnemy("scout_drone");
                if (scout != null) Check(Math.Abs(CombatMath.EnemyHitRadius(scout) - scout.Radius * 1.3f) < 0.0001f, "drone hit radius is unchanged");
                Check(CombatMath.EnemyHitRadius(null) == 0f, "null enemy hit radius is 0");
            }

            // Rewards: solo horde pays like a survival run, counts as solo, and stores the best level.
            Check(RewardCalculator.IsSurvivalMode(GameMode.SoloZombieHorde), "solo horde counts as survival for best level stats");
            Check(!RewardCalculator.IsMultiplayerMode(GameMode.SoloZombieHorde), "solo horde does not count as multiplayer");
            var save = NewSave(catalog);
            var run = new MatchResultInput
            {
                MatchId = "solo-horde-1", Mode = GameMode.SoloZombieHorde, Difficulty = 0, Completed = true, Won = false,
                Eliminations = 22, Deaths = 1, WavesCleared = 6, DurationSeconds = 240f, Score = 1800
            };
            var claim = RewardService.ClaimMatchRewards(save, run, catalog, Now);
            Check(claim.Success, "solo horde rewards claimed: " + claim.Message);
            Check(claim.Reward.Eligible, "solo horde run is eligible for rewards");
            Equal(50 + 22 * 5 + 6 * 20, claim.Reward.TotalCoins, "solo horde reward total");
            bool hasWinLine = false;
            for (int i = 0; i < claim.Reward.Lines.Count; i++) if (claim.Reward.Lines[i].TxType == TransactionType.MatchWin) hasWinLine = true;
            Check(!hasWinLine, "solo horde run has no victory bonus");
            Equal(6, save.Stats.BestSurvivalWave, "solo horde best level saved");
            Equal(0, save.Stats.MultiplayerMatches, "solo horde does not raise multiplayer match count");
            Equal(1, save.Stats.MatchesPlayed, "solo horde counts as a played match");
            Equal(GameMode.SoloZombieHorde, save.MatchHistory[save.MatchHistory.Count - 1].Mode, "solo horde recorded in match history");
            var again = RewardService.ClaimMatchRewards(save, run, catalog, Now);
            Check(!again.Success && again.Code == ResultCode.Duplicate, "solo horde rewards cannot be claimed twice");
            // A later, shorter run pays out but does not lower the saved best level.
            var shortRun = new MatchResultInput
            {
                MatchId = "solo-horde-2", Mode = GameMode.SoloZombieHorde, Difficulty = 0, Completed = true, Won = false,
                Eliminations = 5, Deaths = 1, WavesCleared = 2, DurationSeconds = 90f, Score = 400
            };
            Check(RewardService.ClaimMatchRewards(save, shortRun, catalog, Now).Success, "second solo horde run claimed");
            Equal(6, save.Stats.BestSurvivalWave, "best level stays at the higher value");
            // A save roundtrip keeps the solo horde record valid.
            string json = SaveCodec.Serialize(save);
            SaveData loaded;
            string error;
            Check(SaveCodec.TryDeserialize(json, catalog, Now, out loaded, out error), "solo horde save roundtrip: " + error);
            bool found = false;
            for (int i = 0; i < loaded.MatchHistory.Count; i++)
                if (loaded.MatchHistory[i].Mode == GameMode.SoloZombieHorde) found = true;
            Check(found, "solo horde match record survives save roundtrip");
        }

        private static void HostMatchRulesTests()
        {
            // Room capacity: the 5th player is refused in Zombie Horde; other multiplayer modes hold 8.
            string reason;
            Check(HostMatchRules.CanJoin(GameMode.CoopZombieHorde, 0, 0, 0, out reason) && reason == "", "first player can join a horde room");
            Check(HostMatchRules.CanJoin(GameMode.CoopZombieHorde, 3, 0, 3, out reason), "4th player can join a horde room");
            Check(!HostMatchRules.CanJoin(GameMode.CoopZombieHorde, 4, 0, 4, out reason), "5th player is refused in a horde room");
            Equal("The room is full (4 players).", reason, "5th player refusal reason");
            Check(!HostMatchRules.CanJoin(GameMode.CoopZombieHorde, 3, 1, 3, out reason), "two joins for the last horde slot: the second is refused");
            Equal("The room is full (4 players).", reason, "pending-join refusal reason");
            Check(!HostMatchRules.CanJoin(GameMode.CoopZombieHorde, 3, 0, 4, out reason), "4 connected clients block a 5th join in a horde room");
            Equal(4, HostMatchRules.RoomCapacity(GameMode.CoopZombieHorde), "horde room capacity is 4");
            Check(HostMatchRules.CanJoin(GameMode.TeamDeathmatch, 7, 0, 7, out reason), "8th player can join a TDM room");
            Check(!HostMatchRules.CanJoin(GameMode.TeamDeathmatch, 8, 0, 8, out reason), "9th player is refused in a TDM room");
            Equal("The room is full (8 players).", reason, "TDM full refusal reason");
            Equal(8, HostMatchRules.RoomCapacity(GameMode.CoopZombieSurvival), "Zombie Survival room capacity is 8");
            Equal(8, HostMatchRules.RoomCapacity(GameMode.CoopMission), "Co-op Mission room capacity is 8");
            Equal(1, HostMatchRules.RoomCapacity(GameMode.SoloZombieHorde), "solo room capacity is 1");
            Check(!HostMatchRules.CanJoin(GameMode.CoopZombieSurvival, 8, 0, 8, out reason), "9th player is refused in Zombie Survival");

            // All players down ends the run (co-op): 4 players, none alive -> run ends; one standing -> keeps going.
            Check(HostMatchRules.CoopRunEnds(GameMode.CoopZombieHorde, 0), "all players down ends the horde run");
            Check(!HostMatchRules.CoopRunEnds(GameMode.CoopZombieHorde, 1), "one standing player keeps the horde run going");
            Check(HostMatchRules.CoopRunEnds(GameMode.CoopZombieSurvival, 0), "all players down ends Zombie Survival");
            Check(!HostMatchRules.CoopRunEnds(GameMode.CoopZombieSurvival, 2), "two standing players keep Zombie Survival going");
            Check(HostMatchRules.CoopRunEnds(GameMode.CoopMission, 0), "all players down ends Co-op Mission");
            Check(!HostMatchRules.CoopRunEnds(GameMode.TeamDeathmatch, 0), "the co-op down rule does not end Team Deathmatch");
            Check(!HostMatchRules.CoopRunEnds(GameMode.FreeForAll, 0), "the co-op down rule does not end Free For All");
            Check(!HostMatchRules.CoopRunEnds(GameMode.SoloZombieHorde, 0), "the co-op down rule does not apply to solo");
            Equal("All operators are down.", HostMatchRules.AllPlayersDownReason, "all-down end reason");

            // Downed players revive on level clear (Zombie Survival and Zombie Horde only).
            Check(HostMatchRules.RevivesDownedOnWaveClear(GameMode.CoopZombieSurvival), "Zombie Survival revives downed players on wave clear");
            Check(HostMatchRules.RevivesDownedOnWaveClear(GameMode.CoopZombieHorde), "Zombie Horde revives downed players on level clear");
            Check(!HostMatchRules.RevivesDownedOnWaveClear(GameMode.CoopMission), "Co-op Mission does not revive on wave clear");
            Check(!HostMatchRules.RevivesDownedOnWaveClear(GameMode.TeamDeathmatch), "Team Deathmatch uses respawn, not level-clear revive");
            Check(!HostMatchRules.RevivesDownedOnWaveClear(GameMode.FreeForAll), "Free For All uses respawn, not level-clear revive");
            Check(!HostMatchRules.RevivesDownedOnWaveClear(GameMode.SoloZombieHorde), "solo horde is not a host co-op mode");

            // Scenario: 4 players in a horde. All 4 are down at once -> the run ends. A level clear revives them -> the run continues.
            var party = new List<HostPlayerMatchState>();
            for (int i = 0; i < 4; i++) party.Add(new HostPlayerMatchState { InMatch = true, Alive = false, Health = 0f });
            Equal(0, HostMatchRules.StandingPlayers(party), "all 4 horde players are down");
            Check(HostMatchRules.CoopRunEnds(GameMode.CoopZombieHorde, HostMatchRules.StandingPlayers(party)), "4 downed horde players end the run");
            if (HostMatchRules.RevivesDownedOnWaveClear(GameMode.CoopZombieHorde))
            {
                for (int i = 0; i < party.Count; i++)
                {
                    if (!party[i].Alive) { party[i].Alive = true; party[i].Health = party[i].MaxHealth; }
                }
            }
            Equal(4, HostMatchRules.StandingPlayers(party), "all 4 players stand again after the level clear");
            Check(!HostMatchRules.CoopRunEnds(GameMode.CoopZombieHorde, HostMatchRules.StandingPlayers(party)), "revived players keep the horde run going");
            bool allFull = true;
            for (int i = 0; i < party.Count; i++) if (party[i].Health < party[i].MaxHealth) allFull = false;
            Check(allFull, "revived players come back at full health");
            party[0].InMatch = false; party[1].Alive = false; party[2].Alive = false; party[3].Alive = false;
            Equal(0, HostMatchRules.StandingPlayers(party), "a player who is not in the match is not standing");
            Check(HostMatchRules.CoopRunEnds(GameMode.CoopZombieSurvival, HostMatchRules.StandingPlayers(party)), "the last downed player ends Zombie Survival");
            Equal(0, HostMatchRules.StandingPlayers(null), "no players means nobody standing");

            // Zombie Survival wins after all waves; the endless horde never ends by level count.
            Check(HostMatchRules.SurvivalWon(GameMode.CoopZombieSurvival, 10, 10), "Zombie Survival wins after all 10 waves");
            Check(!HostMatchRules.SurvivalWon(GameMode.CoopZombieSurvival, 9, 10), "Zombie Survival continues before the last wave");
            Check(!HostMatchRules.SurvivalWon(GameMode.CoopZombieHorde, 10, 10), "endless horde does not win after 10 levels");
            Check(!HostMatchRules.SurvivalWon(GameMode.CoopZombieHorde, 500, 10), "endless horde keeps going after any number of levels");
            Check(!HostMatchRules.SurvivalWon(GameMode.CoopMission, 10, 10), "Co-op Mission does not use the survival wave win");

            // Rematch resets the room: fresh counters, timer, waves and zone; every player starts clean.
            HostMatchStart start = HostMatchRules.BeginMatch(GameMode.CoopZombieHorde, 1, "match-2", 300f);
            Equal(GameMode.CoopZombieHorde, start.Mode, "rematch keeps the room mode");
            Equal(1, start.Difficulty, "rematch keeps the room difficulty");
            Equal("match-2", start.MatchId, "rematch uses a new match id");
            Equal(0f, start.ElapsedSeconds, "rematch elapsed time is zero");
            Equal(0, start.Wave, "rematch wave counter is zero");
            Equal(0, start.WavesCleared, "rematch cleared-wave counter is zero");
            Check(!start.WaveActive, "rematch has no active wave yet");
            Equal(0f, start.RoundTimeLeft, "horde rematch has no round timer");
            Equal(-1, start.ZoneHolder, "rematch zone is neutral");
            Equal(0f, start.ZoneProgress, "rematch zone progress is zero");
            Equal(0f, start.ZonePoints0, "rematch blue points are zero");
            Equal(0f, start.ZonePoints1, "rematch orange points are zero");
            Equal(0, start.SpawnedCounter, "rematch enemy counter is zero");
            HostMatchStart tdm = HostMatchRules.BeginMatch(GameMode.TeamDeathmatch, 0, "match-3", 300f);
            Equal(300f, tdm.RoundTimeLeft, "TDM rematch gets a full round timer");
            Equal(300f, HostMatchRules.RoundTimeFor(GameMode.CaptureTheZone, 300f), "Capture the Zone has a round timer");
            Equal(0f, HostMatchRules.RoundTimeFor(GameMode.CoopZombieHorde, 300f), "Zombie Horde has no round timer");
            Equal(10, HostMatchRules.WaveCountFor(GameMode.CoopZombieSurvival, 10), "Zombie Survival wave count is 10");
            Equal(0, HostMatchRules.WaveCountFor(GameMode.CoopZombieHorde, 10), "endless horde has no final wave count");

            var used = new HostPlayerMatchState
            {
                InMatch = false, Alive = false, Health = 0f, MaxHealth = 100f, Score = 420, Kills = 17, Deaths = 5,
                RespawnAt = 123f, HealPending = 40f, HealRate = 8f, LastFireAt = 200f, LastEquipAt = 195f
            };
            HostMatchRules.ResetPlayerForMatch(used);
            Check(used.InMatch && used.Alive, "rematch puts every player back in the match and alive");
            Equal(100f, used.Health, "rematch restores full health");
            Equal(100f, used.MaxHealth, "rematch keeps full max health");
            Equal(0, used.Score, "rematch resets score");
            Equal(0, used.Kills, "rematch resets eliminations");
            Equal(0, used.Deaths, "rematch resets deaths");
            Equal(0f, used.RespawnAt, "rematch clears the respawn timer");
            Equal(0f, used.HealPending, "rematch clears the pending heal");
            Equal(0f, used.HealRate, "rematch clears the heal rate");
            Equal(-99f, used.LastFireAt, "rematch clears the fire cooldown");
            Equal(-99f, used.LastEquipAt, "rematch clears the equipment cooldown");
        }

        private static void AimFromEye(float tx, float ty, float tz, out float dx, out float dy, out float dz)
        {
            dx = tx - 0f; dy = ty - 1.2f; dz = tz - 0f;
            float len = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            dx /= len; dy /= len; dz /= len;
        }

        private static void TargetingMathTests()
        {
            float dx, dy, dz, along;
            // Body axis: straight ahead at eye height.
            float d = TargetingMath.ClosestBodyDistance(0f, 1.2f, 0f, 0f, 0f, 1f, 0.3f, 0f, 5f, 50f, out along);
            Check(Math.Abs(d - 0.3f) < 0.001f, "body axis distance is the sideways offset");
            Check(Math.Abs(along - 5f) < 0.001f, "body axis along is the distance to the body");

            var list = new List<AimCandidate>();
            // Single target straight ahead.
            list.Add(new AimCandidate { Id = 1, X = 0f, Y = 0f, Z = 5f });
            AimFromEye(0f, 1.2f, 5f, out dx, out dy, out dz);
            var pick = TargetingMath.Pick(0f, 1.2f, 0f, dx, dy, dz, 50f, TargetingMath.BodyRadius, list, -1);
            Check(pick.Hit && pick.Id == 1, "center shot hits");
            Check(Math.Abs(pick.Along - 5f) < 0.001f, "hit distance along ray");

            // Sideways offset inside the body radius hits; outside misses for pellets but is inside the lock radius.
            list.Clear(); list.Add(new AimCandidate { Id = 2, X = 0.4f, Y = 0f, Z = 5f });
            pick = TargetingMath.Pick(0f, 1.2f, 0f, 0f, 0f, 1f, 50f, TargetingMath.BodyRadius, list, -1);
            Check(pick.Hit && pick.Id == 2, "0.40 m off-axis is a hit");
            list.Clear(); list.Add(new AimCandidate { Id = 3, X = 0.6f, Y = 0f, Z = 5f });
            pick = TargetingMath.Pick(0f, 1.2f, 0f, 0f, 0f, 1f, 50f, TargetingMath.BodyRadius, list, -1);
            Check(!pick.Hit, "0.60 m off-axis is a miss for loose pellets");
            pick = TargetingMath.Pick(0f, 1.2f, 0f, 0f, 0f, 1f, 50f, TargetingMath.LockRadius, list, -1);
            Check(pick.Hit && pick.Id == 3, "0.60 m off-axis is inside the aim-assist lock radius");

            // Two players side by side: aim at A -> A, also when a stale hint names B.
            list.Clear();
            list.Add(new AimCandidate { Id = 10, X = 0.35f, Y = 0f, Z = 5f });
            list.Add(new AimCandidate { Id = 11, X = -0.35f, Y = 0f, Z = 5f });
            AimFromEye(0.35f, 1.2f, 5f, out dx, out dy, out dz);
            pick = TargetingMath.Pick(0f, 1.2f, 0f, dx, dy, dz, 50f, TargetingMath.LockRadius, list, -1);
            Check(pick.Hit && pick.Id == 10, "side by side, aim at A -> A without hint");
            pick = TargetingMath.Pick(0f, 1.2f, 0f, dx, dy, dz, 50f, TargetingMath.LockRadius, list, 10);
            Check(pick.Hit && pick.Id == 10, "side by side, aim at A -> A with hint A");
            pick = TargetingMath.Pick(0f, 1.2f, 0f, dx, dy, dz, 50f, TargetingMath.LockRadius, list, 11);
            Check(pick.Hit && pick.Id == 10, "stale hint B does not steal a clear shot at A");
            AimFromEye(-0.35f, 1.2f, 5f, out dx, out dy, out dz);
            pick = TargetingMath.Pick(0f, 1.2f, 0f, dx, dy, dz, 50f, TargetingMath.LockRadius, list, 10);
            Check(pick.Hit && pick.Id == 11, "side by side, aim at B -> B even with stale hint A");

            // Aim exactly between them: both equally off-axis -> the nearer player wins.
            list.Clear();
            list.Add(new AimCandidate { Id = 20, X = 0.35f, Y = 0f, Z = 6f });
            list.Add(new AimCandidate { Id = 21, X = -0.35f, Y = 0f, Z = 4.5f });
            pick = TargetingMath.Pick(0f, 1.2f, 0f, 0f, 0f, 1f, 50f, TargetingMath.LockRadius, list, -1);
            Check(pick.Hit && pick.Id == 21, "tie in offset -> nearer player wins");

            // Tight pair (0.2 m apart): the crosshair hint decides inside the assist band.
            list.Clear();
            list.Add(new AimCandidate { Id = 30, X = 0.30f, Y = 0f, Z = 5f });
            list.Add(new AimCandidate { Id = 31, X = 0.10f, Y = 0f, Z = 5f });
            pick = TargetingMath.Pick(0f, 1.2f, 0f, 0f, 0f, 1f, 50f, TargetingMath.LockRadius, list, -1);
            Check(pick.Hit && pick.Id == 31, "tight pair, no hint -> closest to aim line");
            pick = TargetingMath.Pick(0f, 1.2f, 0f, 0f, 0f, 1f, 50f, TargetingMath.LockRadius, list, 30);
            Check(pick.Hit && pick.Id == 30, "tight pair, hint A wins inside dominance margin");

            // Hinted player outside the pellet radius is ignored for loose pellets.
            list.Clear(); list.Add(new AimCandidate { Id = 32, X = 0.6f, Y = 0f, Z = 5f });
            pick = TargetingMath.Pick(0f, 1.2f, 0f, 0f, 0f, 1f, 50f, TargetingMath.BodyRadius, list, 32);
            Check(!pick.Hit, "hint outside pellet radius is rejected");

            // Two players in one line: the nearer one blocks the farther one, even with a hint for the far one.
            list.Clear();
            list.Add(new AimCandidate { Id = 40, X = 0f, Y = 0f, Z = 7f });
            list.Add(new AimCandidate { Id = 41, X = 0f, Y = 0f, Z = 3.5f });
            pick = TargetingMath.Pick(0f, 1.2f, 0f, 0f, 0f, 1f, 50f, TargetingMath.LockRadius, list, 40);
            Check(pick.Hit && pick.Id == 41, "in line -> nearer player blocks and wins even with hint for far one");
            pick = TargetingMath.Pick(0f, 1.2f, 0f, 0f, 0f, 1f, 50f, TargetingMath.LockRadius, list, 41);
            Check(pick.Hit && pick.Id == 41, "in line -> nearer player wins with hint for near one");

            // Head-height and feet shots still hit the vertical capsule.
            list.Clear(); list.Add(new AimCandidate { Id = 50, X = 0f, Y = 0f, Z = 6f });
            AimFromEye(0f, 1.8f, 6f, out dx, out dy, out dz);
            pick = TargetingMath.Pick(0f, 1.2f, 0f, dx, dy, dz, 50f, TargetingMath.BodyRadius, list, -1);
            Check(pick.Hit && pick.Id == 50, "high head shot hits");
            AimFromEye(0f, 0.1f, 6f, out dx, out dy, out dz);
            pick = TargetingMath.Pick(0f, 1.2f, 0f, dx, dy, dz, 50f, TargetingMath.BodyRadius, list, -1);
            Check(pick.Hit && pick.Id == 50, "low feet shot hits");

            // A player right beside the shooter is still a valid target when aimed at.
            list.Clear(); list.Add(new AimCandidate { Id = 60, X = 0f, Y = 0f, Z = 1.2f });
            AimFromEye(0f, 1.2f, 1.2f, out dx, out dy, out dz);
            pick = TargetingMath.Pick(0f, 1.2f, 0f, dx, dy, dz, 50f, TargetingMath.LockRadius, list, -1);
            Check(pick.Hit && pick.Id == 60, "close-range target hits");

            // Behind the shooter or beyond weapon range: miss.
            list.Clear(); list.Add(new AimCandidate { Id = 70, X = 0f, Y = 0f, Z = -5f });
            pick = TargetingMath.Pick(0f, 1.2f, 0f, 0f, 0f, 1f, 50f, TargetingMath.LockRadius, list, -1);
            Check(!pick.Hit, "player behind the shooter is not hit");
            list.Clear(); list.Add(new AimCandidate { Id = 71, X = 0f, Y = 0f, Z = 30f });
            pick = TargetingMath.Pick(0f, 1.2f, 0f, 0f, 0f, 1f, 20f, TargetingMath.LockRadius, list, -1);
            Check(!pick.Hit, "player beyond weapon range is not hit");

            // No candidates.
            list.Clear();
            pick = TargetingMath.Pick(0f, 1.2f, 0f, 0f, 0f, 1f, 50f, TargetingMath.LockRadius, list, -1);
            Check(!pick.Hit && pick.Id == -1, "empty candidate list -> no target");
            pick = TargetingMath.Pick(0f, 1.2f, 0f, 0f, 0f, 0f, 50f, TargetingMath.LockRadius, list, -1);
            Check(!pick.Hit, "zero direction -> no target");
        }

        private static void MissionTrackerTests()
        {
            var catalog = GameDefaults.CreateCatalog();
            var def = catalog.FindMission("mission_heavy_metal");
            var tracker = new MissionTracker(def);
            tracker.Tick(10f);
            Check(tracker.TimeLeft < def.TimeLimitSeconds, "timer runs");
            Check(!tracker.OnElimination(EnemyType.HeavyDrone, 250), "first heavy not enough");
            Check(!tracker.OnElimination(EnemyType.ScoutDrone, 50), "escort does not count");
            Equal(1, tracker.Progress, "progress after one heavy");
            Check(tracker.OnElimination(EnemyType.HeavyDrone, 250), "second heavy completes mission");
            Check(tracker.Completed && !tracker.Failed, "mission complete");
            Equal("COMPLETE", tracker.ProgressText, "complete text");

            var timed = new MissionTracker(catalog.FindMission("mission_first_contact"));
            for (int i = 0; i < 7; i++) timed.OnElimination(EnemyType.ScoutDrone, 50);
            Check(!timed.Completed, "7 of 8 not complete");
            timed.Tick(500f);
            Check(timed.Failed, "timed mission fails when clock runs out");
            Check(!timed.OnElimination(EnemyType.ScoutDrone, 50), "failed mission ignores kills");

            var waveMission = new MissionTracker(catalog.FindMission("mission_signal_blackout"));
            Check(!waveMission.IsTimed, "wave mission has no time limit");
            for (int w = 1; w <= 4; w++) waveMission.OnWaveCleared(w);
            Check(waveMission.Completed && waveMission.Progress == 4, "wave mission completes");

            var scoreMission = new MissionTracker(catalog.FindMission("mission_grid_assault"));
            for (int i = 0; i < 9; i++) scoreMission.OnElimination(EnemyType.CombatDrone, 250);
            Check(!scoreMission.Completed && scoreMission.Progress == 2250, "score accumulates");
            Check(scoreMission.OnElimination(EnemyType.CombatDrone, 250), "score target completes");
            foreach (var m in catalog.Missions)
            {
                var t = new MissionTracker(m);
                Check(t.BuildMissionWave(1).Count > 0, m.Id + " spawns enemies");
            }
        }

        private static void ZoneCaptureTests()
        {
            var match = new ZoneCaptureMatch(3, 4f, 120f);
            Equal(3, match.Zones.Count, "three zones");
            int zone0 = 0;
            Func<int, bool> team1 = delegate(int i) { return i == zone0; };
            Func<int, bool> none = delegate(int i) { return false; };
            for (int i = 0; i < 60; i++) match.Tick(0.1f, team1, none);
            Equal(1, match.Zones[0].OwnerTeam, "team 1 captures zone after 6 seconds");
            Check(match.ScoreTeam1 > 0, "owner scores points");
            Equal(0, match.ScoreTeam2, "other team does not score");
            int scoreBefore = match.ScoreTeam1;
            for (int i = 0; i < 10; i++) match.Tick(0.1f, team1, none);
            Check(match.ScoreTeam1 > scoreBefore, "score keeps growing");
            Equal(match.Zones[0], match.FindZoneAt(match.Zones[0].Center), "zone lookup by position");
            Check(match.FindZoneAt(new Vec2(100f, 100f)) == null, "outside any zone returns null");
            match.AddKillScore(2);
            Equal(match.KillScore, match.ScoreTeam2, "kill score added");
            Equal(1, match.Team2Kills, "kill counted");
            for (int i = 0; i < 2000; i++) match.Tick(0.1f, team1, none);
            Check(match.IsFinished, "match finishes on time or score");
        }

        private static void FullGameplayRoundtrip()
        {
            var catalog = GameDefaults.CreateCatalog();
            var save = NewSave(catalog);
            var rng = new XorShiftRng(4242);

            // Play a few matches, buy a weapon, open a case, save, reload, and verify everything stuck.
            RewardService.ClaimMatchRewards(save, EliminationInput("rt-1", 16, true), catalog, Now);
            RewardService.ClaimMatchRewards(save, EliminationInput("rt-2", 9, false), catalog, Now + 300);
            var backpack = new MatchResultInput { MatchId = "rt-3", Mode = GameMode.Survival, Difficulty = 1, Completed = true, Won = false, Eliminations = 20, WavesCleared = 8, DurationSeconds = 400f, Score = 4000 };
            RewardService.ClaimMatchRewards(save, backpack, catalog, Now + 600);
            Equal(8, save.Stats.BestSurvivalWave, "best survival wave");
            var purchase = MarketplaceService.PurchaseWeapon(save, "ar_vanguard", catalog, Now + 700);
            Check(purchase.Success, "can afford ar_vanguard after matches: " + purchase.Message);
            string json = SaveCodec.Serialize(save);
            var result = SaveCodec.Recover(json, null, catalog, Now + 800);
            Check(!result.HadProblem, "reload clean");
            var loaded = result.Data;
            Equal(save.Wallet.Coins, loaded.Wallet.Coins, "coins persisted");
            Equal(save.Profile.TotalXp, loaded.Profile.TotalXp, "xp persisted");
            Equal(save.Inventory.OwnedWeapons.Count, loaded.Inventory.OwnedWeapons.Count, "weapons persisted");
            Equal(CaseService.GetCaseCount(save, GameDefaults.StandardCaseId), CaseService.GetCaseCount(loaded, GameDefaults.StandardCaseId), "cases persisted");
            Equal(save.Stats.MatchesPlayed, loaded.Stats.MatchesPlayed, "stats persisted");
            Equal(save.MatchHistory.Count, loaded.MatchHistory.Count, "match history persisted");
            Check(ProgressionService.LevelFromTotalXp(loaded.Profile.TotalXp, catalog.Config) >= 3, "level progressed");

            // Open every case the profile owns and make sure the reload is still stable.
            int guard = 0;
            while (CaseService.GetCaseCount(loaded, GameDefaults.StandardCaseId) > 0 && guard++ < 20)
            {
                var open = CaseService.OpenCase(loaded, GameDefaults.StandardCaseId, rng, catalog, Now + 900 + guard);
                Check(open.Success, "case open in loop");
            }
            string json2 = SaveCodec.Serialize(loaded);
            SaveData reloaded; string err;
            Check(SaveCodec.TryDeserialize(json2, catalog, Now + 1000, out reloaded, out err), "second reload ok");
            Equal(loaded.Wallet.Coins, reloaded.Wallet.Coins, "coins persisted after cases");
            Check(reloaded.Wallet.Coins >= 0, "non-negative balance after full flow");
            Check(reloaded.Profile.Username.Length <= SaveCodec.MaxUsernameLength, "username valid");
        }
    }
}
