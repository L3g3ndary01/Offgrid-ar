using System;
using System.Collections.Generic;

namespace Offgrid.Core
{
    public sealed class CaseOddsEntry
    {
        public CaseOutcomeType Outcome;
        public int Weight;
        public float Probability;
        public string Label = "";
        public string Description = "";
    }

    public sealed class CaseOpenResult
    {
        public bool Success;
        public string Code = ResultCode.Ok;
        public string Message = "";
        public CaseHistoryEntry Entry;
        public int CoinsAwarded;
        public int XpAwarded;
        public string WeaponUnlocked = "";
        public bool DuplicateConverted;
        public int CompensationCoins;
        public List<LevelUpEvent> LevelUps = new List<LevelUpEvent>();
        public List<AchievementDef> AchievementsUnlocked = new List<AchievementDef>();
        public int LevelCoinsAwarded;
    }

    /// <summary>Reward case inventory and opening. One case always produces exactly one outcome.</summary>
    public static class CaseService
    {
        public static int GetCaseCount(SaveData save, string caseId)
        {
            if (save == null || string.IsNullOrEmpty(caseId)) return 0;
            for (int i = 0; i < save.Cases.Owned.Count; i++)
            {
                var stack = save.Cases.Owned[i];
                if (stack != null && stack.CaseId == caseId) return stack.Count;
            }
            return 0;
        }

        public static OperationResult AddCase(SaveData save, string caseId, int count, string eventId, GameCatalog catalog)
        {
            if (save == null || catalog == null) return OperationResult.Fail(ResultCode.Invalid, "No save data.");
            if (catalog.FindCase(caseId) == null) return OperationResult.Fail(ResultCode.NotFound, "Case not found.");
            if (count <= 0) return OperationResult.Fail(ResultCode.InvalidAmount, "Invalid case count.");
            if (!string.IsNullOrEmpty(eventId))
            {
                if (!EconomyService.MarkEventProcessed(save, eventId, catalog.Config))
                    return OperationResult.Fail(ResultCode.Duplicate, "This case reward was already granted.");
            }
            for (int i = 0; i < save.Cases.Owned.Count; i++)
            {
                var stack = save.Cases.Owned[i];
                if (stack != null && stack.CaseId == caseId)
                {
                    stack.Count += count;
                    return OperationResult.Ok(DescribeCaseName(catalog, caseId) + " x" + count);
                }
            }
            save.Cases.Owned.Add(new OwnedCaseStack { CaseId = caseId, Count = count });
            return OperationResult.Ok(DescribeCaseName(catalog, caseId) + " x" + count);
        }

        private static string DescribeCaseName(GameCatalog catalog, string caseId)
        {
            var def = catalog.FindCase(caseId);
            return def != null ? def.DisplayName : caseId;
        }

        /// <summary>True odds shown to the player before opening. Probabilities are weight / total weight.</summary>
        public static List<CaseOddsEntry> GetOdds(CaseDef def, GameCatalog catalog)
        {
            var list = new List<CaseOddsEntry>();
            if (def == null) return list;
            int total = def.TotalWeight;
            if (total <= 0) return list;
            for (int i = 0; i < def.Entries.Count; i++)
            {
                var entry = def.Entries[i];
                var odds = new CaseOddsEntry
                {
                    Outcome = entry.Outcome,
                    Weight = entry.Weight,
                    Probability = (float)entry.Weight / total
                };
                switch (entry.Outcome)
                {
                    case CaseOutcomeType.Nothing:
                        odds.Label = "Nothing";
                        odds.Description = "Empty compartment. No reward.";
                        break;
                    case CaseOutcomeType.Xp:
                        odds.Label = "XP Reward";
                        odds.Description = entry.MinXp + " - " + entry.MaxXp + " XP";
                        break;
                    case CaseOutcomeType.Coins:
                        odds.Label = "Coin Reward";
                        odds.Description = entry.MinCoins + " - " + entry.MaxCoins + " OFFGRID COINS";
                        break;
                    case CaseOutcomeType.WeaponUnlock:
                        odds.Label = "Weapon Unlock";
                        odds.Description = "Random weapon from pool tier " + entry.PoolTier + ". Owned weapons convert to coin compensation.";
                        break;
                    case CaseOutcomeType.RareWeaponUnlock:
                        odds.Label = "Rare Weapon Unlock";
                        odds.Description = "Random rare weapon from pool tier " + entry.PoolTier + ". Owned weapons convert to coin compensation.";
                        break;
                }
                list.Add(odds);
            }
            return list;
        }

        public static CaseOpenResult OpenCase(SaveData save, string caseId, IRandomSource rng, GameCatalog catalog, long nowUnix, string openId = null)
        {
            var result = new CaseOpenResult();
            if (save == null || catalog == null || rng == null)
            {
                result.Code = ResultCode.Invalid;
                result.Message = "Invalid request.";
                return result;
            }
            var def = catalog.FindCase(caseId);
            if (def == null)
            {
                result.Code = ResultCode.NotFound;
                result.Message = "Case not found.";
                return result;
            }
            if (string.IsNullOrEmpty(openId)) openId = Guid.NewGuid().ToString("N");
            for (int i = 0; i < save.Cases.History.Count; i++)
            {
                if (save.Cases.History[i] != null && save.Cases.History[i].OpenId == openId)
                {
                    result.Code = ResultCode.Duplicate;
                    result.Message = "This case was already opened.";
                    return result;
                }
            }
            if (GetCaseCount(save, caseId) <= 0)
            {
                result.Code = ResultCode.Empty;
                result.Message = "You have no " + def.DisplayName + ".";
                return result;
            }
            int totalWeight = def.TotalWeight;
            if (totalWeight <= 0)
            {
                result.Code = ResultCode.Invalid;
                result.Message = "Case has no reward table.";
                return result;
            }

            // Consume the case first so an exception later can never allow a second opening.
            RemoveCase(save, caseId, 1);

            CaseEntryDef chosen = RollEntry(def, rng);
            var entry = new CaseHistoryEntry
            {
                OpenId = openId,
                UnixTime = nowUnix,
                CaseId = caseId,
                Outcome = chosen.Outcome
            };

            switch (chosen.Outcome)
            {
                case CaseOutcomeType.Nothing:
                    entry.RewardDescription = "Empty compartment. No reward this time.";
                    break;

                case CaseOutcomeType.Xp:
                {
                    int xp = rng.Range(chosen.MinXp, chosen.MaxXp);
                    entry.Xp = xp;
                    entry.RewardDescription = "+" + xp + " XP";
                    var levelUps = ProgressionService.ApplyXp(save, xp, catalog, nowUnix);
                    result.LevelUps = levelUps;
                    for (int i = 0; i < levelUps.Count; i++) result.LevelCoinsAwarded += levelUps[i].CoinsAwarded;
                    break;
                }

                case CaseOutcomeType.Coins:
                {
                    int coins = rng.Range(chosen.MinCoins, chosen.MaxCoins);
                    entry.Coins = coins;
                    entry.RewardDescription = "+" + coins + " OFFGRID COINS";
                    EconomyService.GrantCoinsInternal(save, coins, TransactionType.CaseCoins, "Case reward: " + def.DisplayName, nowUnix, "");
                    break;
                }

                case CaseOutcomeType.WeaponUnlock:
                case CaseOutcomeType.RareWeaponUnlock:
                {
                    var pool = catalog.WeaponsInPool(chosen.PoolTier);
                    if (pool.Count == 0)
                    {
                        // Safety fallback: never leave the player with nothing because of a bad table.
                        int fallback = Math.Max(chosen.MinCoins, 50);
                        entry.Outcome = CaseOutcomeType.Coins;
                        entry.Coins = fallback;
                        entry.RewardDescription = "+" + fallback + " OFFGRID COINS (no weapon in pool)";
                        EconomyService.GrantCoinsInternal(save, fallback, TransactionType.CaseCoins, "Case fallback reward", nowUnix, "");
                        break;
                    }
                    WeaponDef weapon = pool[rng.NextInt(pool.Count)];
                    entry.WeaponId = weapon.Id;
                    if (IsWeaponOwned(save, weapon.Id))
                    {
                        int compensation = Math.Max(50, weapon.DuplicateCompensation);
                        entry.WasDuplicate = true;
                        entry.CompensationCoins = compensation;
                        entry.Coins = compensation;
                        entry.RewardDescription = "Duplicate " + weapon.DisplayName + " converted to " + compensation + " OFFGRID COINS";
                        result.DuplicateConverted = true;
                        result.CompensationCoins = compensation;
                        EconomyService.GrantCoinsInternal(save, compensation, TransactionType.CaseCompensation,
                            "Duplicate weapon compensation: " + weapon.DisplayName, nowUnix, "");
                    }
                    else
                    {
                        save.Inventory.OwnedWeapons.Add(weapon.Id);
                        entry.RewardDescription = "Weapon unlocked: " + weapon.DisplayName;
                        result.WeaponUnlocked = weapon.Id;
                    }
                    break;
                }
            }

            save.Stats.CasesOpened++;
            save.Cases.History.Add(entry);
            if (save.Cases.History.Count > catalog.Config.MaxCaseHistoryStored)
                save.Cases.History.RemoveRange(0, save.Cases.History.Count - catalog.Config.MaxCaseHistoryStored);

            var achievements = AchievementService.Refresh(save, catalog, nowUnix);
            result.AchievementsUnlocked = achievements.NewlyUnlocked;

            result.Success = true;
            result.Code = ResultCode.Ok;
            result.Entry = entry;
            result.CoinsAwarded = entry.Coins;
            result.XpAwarded = entry.Xp;
            result.Message = entry.RewardDescription;
            return result;
        }

        private static bool IsWeaponOwned(SaveData save, string weaponId)
        {
            return save.Inventory.OwnedWeapons.Contains(weaponId);
        }

        private static CaseEntryDef RollEntry(CaseDef def, IRandomSource rng)
        {
            int total = def.TotalWeight;
            if (total <= 0) return new CaseEntryDef { Outcome = CaseOutcomeType.Nothing, Weight = 1 };
            double roll = rng.NextDouble() * total;
            double cumulative = 0;
            CaseEntryDef last = def.Entries[def.Entries.Count - 1];
            for (int i = 0; i < def.Entries.Count; i++)
            {
                var entry = def.Entries[i];
                if (entry.Weight <= 0) continue;
                cumulative += entry.Weight;
                if (roll < cumulative) return entry;
                last = entry;
            }
            return last;
        }

        private static void RemoveCase(SaveData save, string caseId, int count)
        {
            for (int i = 0; i < save.Cases.Owned.Count; i++)
            {
                var stack = save.Cases.Owned[i];
                if (stack != null && stack.CaseId == caseId && stack.Count > 0)
                {
                    stack.Count -= count;
                    if (stack.Count <= 0) save.Cases.Owned.RemoveAt(i);
                    return;
                }
            }
        }
    }
}
