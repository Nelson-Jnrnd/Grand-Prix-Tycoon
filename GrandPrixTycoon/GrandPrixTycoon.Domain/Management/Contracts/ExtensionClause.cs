namespace GrandPrixTycoon.Domain.Management.Contracts
{
    public sealed class ExtensionClause : ContractTerms
    {
        public ExtensionClause(Guid id, string name, ClauseParty invokedBy, Condition condition, DateOnly extendedEndDate, OptionType optionType)
            : base(id, name, invokedBy, condition)
        {
            ExtendedEndDate = extendedEndDate;
            OptionType = optionType;
        }

        public ExtensionClause(string name, ClauseParty invokedBy, Condition condition, DateOnly extendedEndDate, OptionType optionType)
            : this(Guid.NewGuid(), name, invokedBy, condition, extendedEndDate, optionType)
        {
        }

        public DateOnly ExtendedEndDate { get; }
        public OptionType OptionType { get; }
    }
}
