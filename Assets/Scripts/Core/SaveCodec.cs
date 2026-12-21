using System;
using System.Collections.Generic;

namespace Offgrid.Core
{
    public sealed class SaveLoadResult
    {
        public SaveData Data;
        public bool LoadedFromBackup;
        public bool CreatedNew;
        public string Error = "";
        public bool HadProblem
        {
            get { return LoadedFromBackup || CreatedNew; }
        }
    }

    /// <summary>Versioned save serialization, migration, validation and backup recovery rules.</summary>
    public static class SaveCodec
    {
        public const int CurrentVersion = 1;
        public const int MaxUsernameLength = 16;

        public static SaveData CreateNew(GameCatalog catalog, long nowUnix, string username = null)
        {
            var config = catalog.Config;
            var save = new SaveData();
            save.Version = CurrentVersion;
            save.CreatedAtUnix = nowUnix;
            save.LastSavedAtUnix = nowUnix;
            save.Profile.PlayerId = Guid.NewGuid().ToString("N");
            save.Profile.Username = string.IsNullOrEmpty(username) ? "Operator-" + save.Profile.PlayerId.Substring(0, 4).ToUpperInvariant() : username;
            save.Wallet.Coins = Math.Max(0, config.StartingCoins);
            save.Loadout.PrimaryWeaponId = "";
            save.Loadout.SecondaryWeaponId = GameDefaults.DefaultPistolId;
            SaveValidator.Normalize(save, catalog, nowUnix, true);
            return save;
        }

        public static string Serialize(SaveData data)
        {
            if (data == null) throw new ArgumentNullException("data");
            return Json.Serialize(data);
        }

        public static bool TryDeserialize(string json, GameCatalog catalog, long nowUnix, out SaveData data, out string error)
        {
            data = null;
            error = "";
            if (string.IsNullOrEmpty(json))
            {
                error = "Save data is empty.";
                return false;
            }
            SaveData parsed;
            string jsonError;
            if (!Json.TryFromJson(json, out parsed, out jsonError) || parsed == null)
            {
                error = "Save data is corrupted: " + (jsonError ?? "unknown error");
                return false;
            }
            if (parsed.Version > CurrentVersion)
            {
                error = "Save data was written by a newer version (" + parsed.Version + ").";
                return false;
            }
            if (parsed.Version < 1)
            {
                // Legacy pre-versioned saves: fill missing structures, then validate.
                parsed = MigrateToCurrent(parsed);
            }
            SaveValidator.Normalize(parsed, catalog, nowUnix, false);
            data = parsed;
            return true;
        }

        private static SaveData MigrateToCurrent(SaveData legacy)
        {
            if (legacy == null) legacy = new SaveData();
            legacy.Version = CurrentVersion;
            // Version 1 is the first public schema; earlier values simply gain default structures.
            return legacy;
        }

        /// <summary>
        /// Chooses between the primary save and its rolling backup. A corrupt primary falls back to the backup.
        /// When both are unusable a fresh profile is created so the game can still start.
        /// </summary>
        public static SaveLoadResult Recover(string primaryJson, string backupJson, GameCatalog catalog, long nowUnix)
        {
            var result = new SaveLoadResult();
            SaveData data;
            string error = null;
            if (!string.IsNullOrEmpty(primaryJson) && TryDeserialize(primaryJson, catalog, nowUnix, out data, out error))
            {
                result.Data = data;
                return result;
            }
            result.Error = error ?? "Primary save is missing.";
            if (!string.IsNullOrEmpty(backupJson) && TryDeserialize(backupJson, catalog, nowUnix, out data, out error))
            {
                result.Data = data;
                result.LoadedFromBackup = true;
                result.Error = "Primary save could not be loaded. Backup restored.";
                return result;
            }
            result.Data = CreateNew(catalog, nowUnix);
            result.CreatedNew = true;
            result.Error = "No usable save was found. A new profile was created.";
            return result;
        }
    }

    /// <summary>Repairs and clamps a loaded save so bad data can never break economy rules.</summary>
    public static class SaveValidator
    {
        public static void Normalize(SaveData save, GameCatalog catalog, long nowUnix, bool isNew)
        {
            if (save == null) return;
            var config = catalog.Config;
            save.Version = SaveCodec.CurrentVersion;
            if (save.Profile == null) save.Profile = new ProfileData();
            if (save.Wallet == null) save.Wallet = new WalletData();
            if (save.Inventory == null) save.Inventory = new InventoryData();
            if (save.Loadout == null) save.Loadout = new LoadoutData();
            if (save.Cases == null) save.Cases = new CaseData();
            if (save.Stats == null) save.Stats = new StatsData();
            if (save.Achievements == null) save.Achievements = new List<AchievementState>();
            if (save.Transactions == null) save.Transactions = new List<TransactionRecord>();
            if (save.MatchHistory == null) save.MatchHistory = new List<MatchRecord>();
            if (save.DailyChallenge == null) save.DailyChallenge = new ChallengeData();
            if (save.Settings == null) save.Settings = new SettingsData();
            if (save.ClaimedLevelRewards == null) save.ClaimedLevelRewards = new List<string>();
            if (save.ProcessedEvents == null) save.ProcessedEvents = new List<string>();
            if (save.Inventory.OwnedWeapons == null) save.Inventory.OwnedWeapons = new List<string>();
            if (save.Inventory.Equipment == null) save.Inventory.Equipment = new List<EquipmentStack>();
            if (save.Loadout.EquipmentSlots == null) save.Loadout.EquipmentSlots = new List<string>();
            if (save.Cases.Owned == null) save.Cases.Owned = new List<OwnedCaseStack>();
            if (save.Cases.History == null) save.Cases.History = new List<CaseHistoryEntry>();

            // Identity
            if (string.IsNullOrEmpty(save.Profile.PlayerId)) save.Profile.PlayerId = Guid.NewGuid().ToString("N");
            save.Profile.Username = SanitizeUsername(save.Profile.Username, save.Profile.PlayerId);
            if (save.Profile.TotalXp < 0) save.Profile.TotalXp = 0;
            if (save.CreatedAtUnix <= 0) save.CreatedAtUnix = nowUnix;

            // Wallet can never be negative.
            if (save.Wallet.Coins < 0) save.Wallet.Coins = 0;
            if (save.Wallet.TotalCoinsEarned < 0) save.Wallet.TotalCoinsEarned = 0;
            if (save.Wallet.TotalCoinsSpent < 0) save.Wallet.TotalCoinsSpent = 0;

            // Stats
            if (save.Stats.MatchesPlayed < 0) save.Stats.MatchesPlayed = 0;
            if (save.Stats.Wins < 0) save.Stats.Wins = 0;
            if (save.Stats.Losses < 0) save.Stats.Losses = 0;
            if (save.Stats.Eliminations < 0) save.Stats.Eliminations = 0;
            if (save.Stats.Deaths < 0) save.Stats.Deaths = 0;
            if (save.Stats.BestSurvivalWave < 0) save.Stats.BestSurvivalWave = 0;
            if (save.Stats.CasesOpened < 0) save.Stats.CasesOpened = 0;
            if (save.Stats.MissionsCompleted < 0) save.Stats.MissionsCompleted = 0;
            if (save.Stats.TotalWavesCleared < 0) save.Stats.TotalWavesCleared = 0;

            // Default weapon is always owned. Remove unknown ids.
            var owned = new List<string>();
            var seenWeapons = new HashSet<string>();
            for (int i = 0; i < save.Inventory.OwnedWeapons.Count; i++)
            {
                string id = save.Inventory.OwnedWeapons[i];
                if (catalog.FindWeapon(id) == null || !seenWeapons.Add(id)) continue;
                owned.Add(id);
            }
            if (!seenWeapons.Contains(GameDefaults.DefaultPistolId))
            {
                owned.Insert(0, GameDefaults.DefaultPistolId);
                seenWeapons.Add(GameDefaults.DefaultPistolId);
            }
            save.Inventory.OwnedWeapons = owned;

            // Equipment: drop unknown ids, merge duplicates, clamp counts. New profiles receive starter equipment.
            if (save.Inventory.Equipment.Count == 0 && (isNew || save.Stats.MatchesPlayed == 0))
            {
                for (int i = 0; i < catalog.Equipment.Count; i++)
                {
                    var def = catalog.Equipment[i];
                    if (def.InitialCount > 0)
                    {
                        save.Inventory.Equipment.Add(new EquipmentStack { EquipmentId = def.Id, Count = Math.Min(def.InitialCount, def.MaxCount) });
                    }
                }
            }
            else
            {
                var merged = new Dictionary<string, int>();
                var order = new List<string>();
                for (int i = 0; i < save.Inventory.Equipment.Count; i++)
                {
                    var stack = save.Inventory.Equipment[i];
                    if (stack == null) continue;
                    var def = catalog.FindEquipment(stack.EquipmentId);
                    if (def == null) continue;
                    int current;
                    if (!merged.TryGetValue(def.Id, out current)) order.Add(def.Id);
                    int clamped = Math.Max(0, stack.Count);
                    merged[def.Id] = Math.Min(def.MaxCount, current + clamped);
                }
                var normalizedStacks = new List<EquipmentStack>();
                for (int i = 0; i < order.Count; i++) normalizedStacks.Add(new EquipmentStack { EquipmentId = order[i], Count = merged[order[i]] });
                save.Inventory.Equipment = normalizedStacks;
            }

            // Loadout validation
            if (!string.IsNullOrEmpty(save.Loadout.PrimaryWeaponId) && !seenWeapons.Contains(save.Loadout.PrimaryWeaponId))
                save.Loadout.PrimaryWeaponId = "";
            if (string.IsNullOrEmpty(save.Loadout.SecondaryWeaponId) || !seenWeapons.Contains(save.Loadout.SecondaryWeaponId))
            {
                if (seenWeapons.Contains(GameDefaults.DefaultPistolId)) save.Loadout.SecondaryWeaponId = GameDefaults.DefaultPistolId;
                else save.Loadout.SecondaryWeaponId = save.Inventory.OwnedWeapons.Count > 0 ? save.Inventory.OwnedWeapons[0] : GameDefaults.DefaultPistolId;
            }
            if (save.Loadout.PrimaryWeaponId == save.Loadout.SecondaryWeaponId && !string.IsNullOrEmpty(save.Loadout.PrimaryWeaponId))
            {
                // Same weapon in both slots is allowed only if nothing else exists; otherwise clear primary.
                if (save.Inventory.OwnedWeapons.Count > 1) save.Loadout.PrimaryWeaponId = "";
            }

            var slots = new List<string>();
            var seenSlots = new HashSet<string>();
            for (int i = 0; i < save.Loadout.EquipmentSlots.Count && slots.Count < 4; i++)
            {
                string id = save.Loadout.EquipmentSlots[i];
                if (string.IsNullOrEmpty(id)) { slots.Add(""); continue; }
                if (catalog.FindEquipment(id) == null || !seenSlots.Add(id)) { slots.Add(""); continue; }
                slots.Add(id);
            }
            if (slots.Count == 0)
            {
                // Default slot layout: first four equipment types, in catalog order.
                for (int i = 0; i < catalog.Equipment.Count && slots.Count < 4; i++)
                {
                    slots.Add(catalog.Equipment[i].Id);
                    seenSlots.Add(catalog.Equipment[i].Id);
                }
            }
            while (slots.Count < 4) slots.Add("");
            save.Loadout.EquipmentSlots = slots;

            // Cases
            var caseMerged = new Dictionary<string, int>();
            var caseOrder = new List<string>();
            for (int i = 0; i < save.Cases.Owned.Count; i++)
            {
                var stack = save.Cases.Owned[i];
                if (stack == null || catalog.FindCase(stack.CaseId) == null) continue;
                int current;
                if (!caseMerged.TryGetValue(stack.CaseId, out current)) caseOrder.Add(stack.CaseId);
                caseMerged[stack.CaseId] = Math.Max(0, current + Math.Max(0, stack.Count));
            }
            var normalizedCases = new List<OwnedCaseStack>();
            for (int i = 0; i < caseOrder.Count; i++)
            {
                if (caseMerged[caseOrder[i]] > 0) normalizedCases.Add(new OwnedCaseStack { CaseId = caseOrder[i], Count = caseMerged[caseOrder[i]] });
            }
            save.Cases.Owned = normalizedCases;
            if (save.Cases.History.Count > config.MaxCaseHistoryStored)
                save.Cases.History.RemoveRange(0, save.Cases.History.Count - config.MaxCaseHistoryStored);
            for (int i = 0; i < save.Cases.History.Count; i++)
            {
                if (save.Cases.History[i] == null) save.Cases.History[i] = new CaseHistoryEntry();
            }

            // Achievements: keep catalog order, add missing entries.
            var states = new Dictionary<string, AchievementState>();
            for (int i = 0; i < save.Achievements.Count; i++)
            {
                var state = save.Achievements[i];
                if (state == null || string.IsNullOrEmpty(state.Id)) continue;
                states[state.Id] = state;
            }
            var normalizedAchievements = new List<AchievementState>();
            for (int i = 0; i < catalog.Achievements.Count; i++)
            {
                AchievementState state;
                if (!states.TryGetValue(catalog.Achievements[i].Id, out state))
                {
                    state = new AchievementState { Id = catalog.Achievements[i].Id };
                }
                if (state.Progress < 0) state.Progress = 0;
                normalizedAchievements.Add(state);
            }
            save.Achievements = normalizedAchievements;

            // Lists with bounds
            if (save.Transactions.Count > config.MaxTransactionsStored)
                save.Transactions.RemoveRange(0, save.Transactions.Count - config.MaxTransactionsStored);
            if (save.MatchHistory.Count > config.MaxMatchHistoryStored)
                save.MatchHistory.RemoveRange(0, save.MatchHistory.Count - config.MaxMatchHistoryStored);
            if (save.ProcessedEvents.Count > config.MaxRewardEventSlots)
                save.ProcessedEvents.RemoveRange(0, save.ProcessedEvents.Count - config.MaxRewardEventSlots);
            for (int i = 0; i < save.MatchHistory.Count; i++)
            {
                if (save.MatchHistory[i] == null) save.MatchHistory[i] = new MatchRecord();
            }
            for (int i = 0; i < save.Transactions.Count; i++)
            {
                if (save.Transactions[i] == null) save.Transactions[i] = new TransactionRecord();
            }

            // Settings ranges
            save.Settings.AimSensitivity = Clamp(save.Settings.AimSensitivity, 0.3f, 2.5f);
            if (save.Settings.AimSensitivity <= 0f) save.Settings.AimSensitivity = 1f;
            save.Settings.MasterVolume = Clamp01(save.Settings.MasterVolume <= 0f && !isNew ? 0f : save.Settings.MasterVolume);
            if (isNew) save.Settings.MasterVolume = 0.85f;
            save.Settings.SfxVolume = Clamp01(isNew ? 0.9f : save.Settings.SfxVolume);
            save.Settings.BoundaryPreset = (int)Clamp(save.Settings.BoundaryPreset, 0, 3);
            save.Settings.GraphicsQuality = (int)Clamp(save.Settings.GraphicsQuality, 0, 2);
            save.Settings.PreferredDifficulty = (int)Clamp(save.Settings.PreferredDifficulty, 0, 2);
            save.Settings.CustomBoundaryWidth = Clamp(save.Settings.CustomBoundaryWidth <= 0f ? 5f : save.Settings.CustomBoundaryWidth, 2f, 10f);
            save.Settings.CustomBoundaryDepth = Clamp(save.Settings.CustomBoundaryDepth <= 0f ? 5f : save.Settings.CustomBoundaryDepth, 2f, 10f);
            save.LastSavedAtUnix = nowUnix;
        }

        public static string SanitizeUsername(string username, string playerId)
        {
            if (string.IsNullOrEmpty(username)) return "Operator";
            var sb = new System.Text.StringBuilder();
            string trimmed = username.Trim();
            for (int i = 0; i < trimmed.Length && sb.Length < SaveCodec.MaxUsernameLength; i++)
            {
                char c = trimmed[i];
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.') sb.Append(c);
                else if (c == ' ') sb.Append('_');
            }
            string result = sb.ToString();
            if (result.Length == 0)
                result = "Operator-" + (string.IsNullOrEmpty(playerId) ? "0000" : playerId.Substring(0, Math.Min(4, playerId.Length)).ToUpperInvariant());
            return result;
        }

        public static float Clamp(float value, float min, float max)
        {
            if (float.IsNaN(value)) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static float Clamp01(float value)
        {
            return Clamp(value, 0f, 1f);
        }
    }
}
