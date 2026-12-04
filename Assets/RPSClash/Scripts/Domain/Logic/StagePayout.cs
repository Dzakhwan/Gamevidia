using System;

namespace RPSClash.Domain.Logic
{
    /// <summary>Money rules for clearing a stage, copied from the balance config.</summary>
    public readonly struct PayoutRules
    {
        public readonly int BasePayout;
        public readonly int PerRemainingHp;
        public readonly int InterestStep;
        public readonly int InterestCap;

        public PayoutRules(int basePayout, int perRemainingHp, int interestStep, int interestCap)
        {
            BasePayout = basePayout;
            PerRemainingHp = perRemainingHp;
            InterestStep = interestStep;
            InterestCap = interestCap;
        }
    }

    /// <summary>
    /// The money earned for clearing a stage: a base amount, a bonus per HP the player still has,
    /// and interest of +1 per <see cref="PayoutRules.InterestStep"/> already saved (capped).
    /// </summary>
    public readonly struct StagePayout
    {
        public readonly int Base;
        public readonly int HpBonus;
        public readonly int Interest;

        public StagePayout(int basePayout, int hpBonus, int interest)
        {
            Base = basePayout;
            HpBonus = hpBonus;
            Interest = interest;
        }

        public int Total => Base + HpBonus + Interest;

        public static StagePayout Calculate(PayoutRules rules, int savedBalance, int remainingHp)
        {
            int basePayout = Math.Max(0, rules.BasePayout);
            int hpBonus = Math.Max(0, remainingHp) * Math.Max(0, rules.PerRemainingHp);
            int interest = rules.InterestStep > 0
                ? Math.Min(Math.Max(0, rules.InterestCap), Math.Max(0, savedBalance) / rules.InterestStep)
                : 0;
            return new StagePayout(basePayout, hpBonus, interest);
        }
    }
}
