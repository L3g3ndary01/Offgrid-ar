using System;
using System.Collections.Generic;

namespace Offgrid.Core
{
    /// <summary>Result of an economy or inventory operation.</summary>
    public sealed class OperationResult
    {
        public bool Success;
        public string Code = ResultCode.Ok;
        public string Message = "";

        public static OperationResult Ok(string message = "")
        {
            return new OperationResult { Success = true, Code = ResultCode.Ok, Message = message ?? "" };
        }

        public static OperationResult Fail(string code, string message)
        {
            return new OperationResult { Success = false, Code = code ?? ResultCode.Invalid, Message = message ?? "" };
        }
    }

    /// <summary>
    /// Wallet rules for OFFGRID COINS. Every change goes through here so balances can never be negative
    /// and the same reward event can never be paid twice.
    /// </summary>
    public static class EconomyService
    {
        public const int MaxSingleGrant = 1000000;

        public static bool IsEventProcessed(SaveData save, string eventId)
        {
            if (save == null || string.IsNullOrEmpty(eventId)) return false;
            return save.ProcessedEvents.Contains(eventId);
        }

        /// <summary>Registers an event key. Returns false when the key was already used.</summary>
        public static bool MarkEventProcessed(SaveData save, string eventId, EconomyConfig config)
        {
            if (string.IsNullOrEmpty(eventId)) return true;
            if (save.ProcessedEvents.Contains(eventId)) return false;
            save.ProcessedEvents.Add(eventId);
            int limit = config != null ? config.MaxRewardEventSlots : 500;
            if (save.ProcessedEvents.Count > limit)
                save.ProcessedEvents.RemoveRange(0, save.ProcessedEvents.Count - limit);
            return true;
        }

        public static OperationResult GrantCoins(SaveData save, int amount, TransactionType type, string note, string eventId, long nowUnix, EconomyConfig config)
        {
            if (save == null) return OperationResult.Fail(ResultCode.Invalid, "No save data.");
            if (amount <= 0) return OperationResult.Fail(ResultCode.InvalidAmount, "Grant amount must be positive.");
            if (amount > MaxSingleGrant) return OperationResult.Fail(ResultCode.InvalidAmount, "Grant amount is too large.");
            if (!string.IsNullOrEmpty(eventId))
            {
                if (save.ProcessedEvents.Contains(eventId))
                    return OperationResult.Fail(ResultCode.Duplicate, "This reward was already claimed.");
                MarkEventProcessed(save, eventId, config);
            }
            GrantCoinsInternal(save, amount, type, note, nowUnix, eventId);
            return OperationResult.Ok("+" + amount + " coins");
        }

        /// <summary>Adds coins without an idempotency check. Callers must guard duplicates themselves.</summary>
        public static void GrantCoinsInternal(SaveData save, int amount, TransactionType type, string note, long nowUnix, string eventId)
        {
            if (save == null || amount <= 0) return;
            save.Wallet.Coins += amount;
            save.Wallet.TotalCoinsEarned += amount;
            RecordTransaction(save, type, amount, note, nowUnix, eventId);
        }

        public static OperationResult SpendCoins(SaveData save, int amount, TransactionType type, string note, string eventId, long nowUnix, EconomyConfig config)
        {
            if (save == null) return OperationResult.Fail(ResultCode.Invalid, "No save data.");
            if (amount <= 0) return OperationResult.Fail(ResultCode.InvalidAmount, "Spend amount must be positive.");
            if (!string.IsNullOrEmpty(eventId) && save.ProcessedEvents.Contains(eventId))
                return OperationResult.Fail(ResultCode.Duplicate, "This purchase was already processed.");
            if (save.Wallet.Coins < amount)
                return OperationResult.Fail(ResultCode.InsufficientFunds, "Not enough OFFGRID COINS.");
            save.Wallet.Coins -= amount;
            save.Wallet.TotalCoinsSpent += amount;
            RecordTransaction(save, type, -amount, note, nowUnix, eventId);
            if (!string.IsNullOrEmpty(eventId)) MarkEventProcessed(save, eventId, config);
            return OperationResult.Ok("-" + amount + " coins");
        }

        private static void RecordTransaction(SaveData save, TransactionType type, long signedAmount, string note, long nowUnix, string eventId)
        {
            save.Transactions.Add(new TransactionRecord
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 12),
                UnixTime = nowUnix,
                Type = type,
                Amount = signedAmount,
                BalanceAfter = save.Wallet.Coins,
                Note = note ?? "",
                EventId = eventId ?? ""
            });
        }

        /// <summary>Trims old records. Call after bulk operations if the save is used without the validator.</summary>
        public static void TrimHistory(SaveData save, EconomyConfig config)
        {
            if (save == null || config == null) return;
            if (save.Transactions.Count > config.MaxTransactionsStored)
                save.Transactions.RemoveRange(0, save.Transactions.Count - config.MaxTransactionsStored);
            if (save.MatchHistory.Count > config.MaxMatchHistoryStored)
                save.MatchHistory.RemoveRange(0, save.MatchHistory.Count - config.MaxMatchHistoryStored);
            if (save.ProcessedEvents.Count > config.MaxRewardEventSlots)
                save.ProcessedEvents.RemoveRange(0, save.ProcessedEvents.Count - config.MaxRewardEventSlots);
        }
    }
}
