namespace GrandPrixTycoon.Domain.Management.Contracts
{
    public sealed class BonusClause : ContractTerms
    {
        public BonusClause(Guid id, string name, ClauseParty invokedBy, Condition condition, decimal amount)
            : base(id, name, invokedBy, condition)
        {
            if (amount <= 0)
                throw new ArgumentOutOfRangeException(nameof(amount), "Bonus amount must be positive.");

            Amount = amount;
        }

        public BonusClause(string name, ClauseParty invokedBy, Condition condition, decimal amount)
            : this(Guid.NewGuid(), name, invokedBy, condition, amount)
        {
        }

        public decimal Amount { get; }
    }
}
