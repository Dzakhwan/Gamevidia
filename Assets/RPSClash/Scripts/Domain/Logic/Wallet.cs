using System;

namespace RPSClash.Domain.Logic
{
    /// <summary>The player's money for a run.</summary>
    public sealed class Wallet
    {
        public int Balance { get; private set; }

        public void Earn(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "Earned amount cannot be negative.");
            Balance += amount;
        }

        public bool CanAfford(int price) => price >= 0 && Balance >= price;

        public bool TrySpend(int price)
        {
            if (!CanAfford(price)) return false;
            Balance -= price;
            return true;
        }
    }
}
