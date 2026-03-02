namespace GrandPrixTycoon.Domain.Management.Contracts
{
    public sealed class ExitClause : ContractTerms
    {
        public ExitClause(Guid id, string name, ClauseParty invokedBy, Condition condition, int noticePeriodMonths)
            : base(id, name, invokedBy, condition)
        {
            if (noticePeriodMonths < 0)
                throw new ArgumentOutOfRangeException(nameof(noticePeriodMonths), "Notice period must be non-negative.");

            NoticePeriodMonths = noticePeriodMonths;
        }

        public ExitClause(string name, ClauseParty invokedBy, Condition condition, int noticePeriodMonths)
            : this(Guid.NewGuid(), name, invokedBy, condition, noticePeriodMonths)
        {
        }

        public int NoticePeriodMonths { get; }
    }
}
