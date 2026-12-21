using System;
using System.Collections.Generic;

namespace Offgrid.Core
{
    public enum WeaponAvailability
    {
        Owned = 0,
        Available = 1,
        LevelLocked = 2,
        InsufficientFunds = 3
    }

    /// <summary>OFFGRID ARMORY: weapon and equipment purchases, loadout rules, equipment charges.</summary>
    public static class MarketplaceService
    {
        public static bool IsOwned(SaveData save, string weaponId)
        {
            if (save == null || string.IsNullOrEmpty(weaponId)) return false;
            return save.Inventory.OwnedWeapons.Contains(weaponId);
        }

        public static WeaponAvailability GetAvailability(SaveData save, WeaponDef def, GameCatalog catalog)
        {
            if (save == null || def == null || catalog == null) return WeaponAvailability.InsufficientFunds;
            if (IsOwned(save, def.Id)) return WeaponAvailability.Owned;
            int level = ProgressionService.LevelFromTotalXp(save.Profile.TotalXp, catalog.Config);
            if (level < def.UnlockLevel) return WeaponAvailability.LevelLocked;
            if (save.Wallet.Coins < def.Price) return WeaponAvailability.InsufficientFunds;
            return WeaponAvailability.Available;
        }

        public static OperationResult PurchaseWeapon(SaveData save, string weaponId, GameCatalog catalog, long nowUnix)
        {
            if (save == null || catalog == null) return OperationResult.Fail(ResultCode.Invalid, "No save data.");
            var def = catalog.FindWeapon(weaponId);
            if (def == null) return OperationResult.Fail(ResultCode.NotFound, "Weapon not found.");
            if (IsOwned(save, weaponId)) return OperationResult.Fail(ResultCode.AlreadyOwned, "You already own this weapon.");
            int level = ProgressionService.LevelFromTotalXp(save.Profile.TotalXp, catalog.Config);
            if (level < def.UnlockLevel)
                return OperationResult.Fail(ResultCode.LevelLocked, "Reach level " + def.UnlockLevel + " to unlock this weapon.");
            if (def.Price > 0)
            {
                var spend = EconomyService.SpendCoins(save, def.Price, TransactionType.MarketplacePurchase,
                    "Purchased " + def.DisplayName, "buy:" + def.Id, nowUnix, catalog.Config);
                if (!spend.Success) return spend;
            }
            save.Inventory.OwnedWeapons.Add(def.Id);

            // Auto-equip into an empty slot to make the purchase immediately useful.
            if (string.IsNullOrEmpty(save.Loadout.PrimaryWeaponId) && def.Category != WeaponCategory.Pistol && def.Price > 0)
            {
                if (save.Loadout.SecondaryWeaponId != def.Id) save.Loadout.PrimaryWeaponId = def.Id;
            }
            return OperationResult.Ok(def.DisplayName + " unlocked.");
        }

        public static int GetEquipmentCount(SaveData save, string equipmentId)
        {
            if (save == null || string.IsNullOrEmpty(equipmentId)) return 0;
            for (int i = 0; i < save.Inventory.Equipment.Count; i++)
            {
                var stack = save.Inventory.Equipment[i];
                if (stack != null && stack.EquipmentId == equipmentId) return stack.Count;
            }
            return 0;
        }

        public static OperationResult PurchaseEquipment(SaveData save, string equipmentId, int quantity, GameCatalog catalog, long nowUnix)
        {
            if (save == null || catalog == null) return OperationResult.Fail(ResultCode.Invalid, "No save data.");
            var def = catalog.FindEquipment(equipmentId);
            if (def == null) return OperationResult.Fail(ResultCode.NotFound, "Equipment not found.");
            if (quantity < 1) return OperationResult.Fail(ResultCode.InvalidAmount, "Invalid quantity.");
            int current = GetEquipmentCount(save, equipmentId);
            int room = def.MaxCount - current;
            if (room <= 0) return OperationResult.Fail(ResultCode.LimitReached, "Equipment storage is full.");
            int buyQuantity = Math.Min(quantity, room);
            int totalPrice = def.Price * buyQuantity;
            if (totalPrice > 0)
            {
                var spend = EconomyService.SpendCoins(save, totalPrice, TransactionType.EquipmentPurchase,
                    "Purchased " + def.DisplayName + " x" + buyQuantity, "", nowUnix, catalog.Config);
                if (!spend.Success) return spend;
            }
            var added = AddEquipment(save, equipmentId, buyQuantity, catalog);
            if (!added.Success) return added;
            return OperationResult.Ok("Acquired " + def.DisplayName + " x" + buyQuantity + ".");
        }

        /// <summary>Adds charges without charging coins. Used for purchases after payment and for rewards.</summary>
        public static OperationResult AddEquipment(SaveData save, string equipmentId, int amount, GameCatalog catalog)
        {
            if (save == null || catalog == null) return OperationResult.Fail(ResultCode.Invalid, "No save data.");
            var def = catalog.FindEquipment(equipmentId);
            if (def == null) return OperationResult.Fail(ResultCode.NotFound, "Equipment not found.");
            if (amount <= 0) return OperationResult.Fail(ResultCode.InvalidAmount, "Invalid amount.");
            for (int i = 0; i < save.Inventory.Equipment.Count; i++)
            {
                var stack = save.Inventory.Equipment[i];
                if (stack != null && stack.EquipmentId == equipmentId)
                {
                    stack.Count = Math.Min(def.MaxCount, stack.Count + amount);
                    return OperationResult.Ok();
                }
            }
            save.Inventory.Equipment.Add(new EquipmentStack { EquipmentId = equipmentId, Count = Math.Min(def.MaxCount, amount) });
            return OperationResult.Ok();
        }

        /// <summary>Consumes one charge. Fails when the stack is empty.</summary>
        public static OperationResult ConsumeEquipment(SaveData save, string equipmentId, int amount = 1)
        {
            if (save == null) return OperationResult.Fail(ResultCode.Invalid, "No save data.");
            if (amount <= 0) return OperationResult.Fail(ResultCode.InvalidAmount, "Invalid amount.");
            for (int i = 0; i < save.Inventory.Equipment.Count; i++)
            {
                var stack = save.Inventory.Equipment[i];
                if (stack != null && stack.EquipmentId == equipmentId)
                {
                    if (stack.Count < amount) return OperationResult.Fail(ResultCode.Empty, "No charges left.");
                    stack.Count -= amount;
                    return OperationResult.Ok();
                }
            }
            return OperationResult.Fail(ResultCode.Empty, "No charges left.");
        }

        public static OperationResult EquipWeapon(SaveData save, bool primary, string weaponId, GameCatalog catalog)
        {
            if (save == null || catalog == null) return OperationResult.Fail(ResultCode.Invalid, "No save data.");
            if (catalog.FindWeapon(weaponId) == null) return OperationResult.Fail(ResultCode.NotFound, "Weapon not found.");
            if (!IsOwned(save, weaponId)) return OperationResult.Fail(ResultCode.NotOwned, "You do not own this weapon.");
            if (primary)
            {
                if (save.Loadout.SecondaryWeaponId == weaponId)
                {
                    // Swap: the previous primary becomes the secondary when possible.
                    string oldPrimary = save.Loadout.PrimaryWeaponId;
                    if (!string.IsNullOrEmpty(oldPrimary) && oldPrimary != weaponId && IsOwned(save, oldPrimary)) save.Loadout.SecondaryWeaponId = oldPrimary;
                    else save.Loadout.SecondaryWeaponId = FindFallbackSecondary(save, catalog, weaponId);
                }
                save.Loadout.PrimaryWeaponId = weaponId;
            }
            else
            {
                if (save.Loadout.PrimaryWeaponId == weaponId)
                {
                    string oldSecondary = save.Loadout.SecondaryWeaponId;
                    if (!string.IsNullOrEmpty(oldSecondary) && oldSecondary != weaponId && IsOwned(save, oldSecondary)) save.Loadout.PrimaryWeaponId = oldSecondary;
                    else save.Loadout.PrimaryWeaponId = "";
                }
                save.Loadout.SecondaryWeaponId = weaponId;
            }
            return OperationResult.Ok();
        }

        private static string FindFallbackSecondary(SaveData save, GameCatalog catalog, string excludeWeaponId)
        {
            for (int i = 0; i < save.Inventory.OwnedWeapons.Count; i++)
            {
                string id = save.Inventory.OwnedWeapons[i];
                if (id != excludeWeaponId) return id;
            }
            return GameDefaults.DefaultPistolId;
        }

        public static OperationResult EquipEquipment(SaveData save, int slot, string equipmentId, GameCatalog catalog)
        {
            if (save == null || catalog == null) return OperationResult.Fail(ResultCode.Invalid, "No save data.");
            if (slot < 0 || slot >= 4) return OperationResult.Fail(ResultCode.Invalid, "Invalid equipment slot.");
            while (save.Loadout.EquipmentSlots.Count < 4) save.Loadout.EquipmentSlots.Add("");
            if (string.IsNullOrEmpty(equipmentId))
            {
                save.Loadout.EquipmentSlots[slot] = "";
                return OperationResult.Ok();
            }
            if (catalog.FindEquipment(equipmentId) == null) return OperationResult.Fail(ResultCode.NotFound, "Equipment not found.");
            if (GetEquipmentCount(save, equipmentId) <= 0) return OperationResult.Fail(ResultCode.NotOwned, "You have no charges of this item.");
            for (int i = 0; i < save.Loadout.EquipmentSlots.Count; i++)
            {
                if (i != slot && save.Loadout.EquipmentSlots[i] == equipmentId) save.Loadout.EquipmentSlots[i] = "";
            }
            save.Loadout.EquipmentSlots[slot] = equipmentId;
            return OperationResult.Ok();
        }

        /// <summary>Active HUD slots: equipment ids in slot order. Empty slots are returned as empty strings.</summary>
        public static string[] GetActiveEquipmentSlots(SaveData save)
        {
            var result = new string[4];
            for (int i = 0; i < 4; i++)
            {
                result[i] = (save != null && save.Loadout.EquipmentSlots != null && i < save.Loadout.EquipmentSlots.Count)
                    ? (save.Loadout.EquipmentSlots[i] ?? "") : "";
            }
            return result;
        }
    }
}
