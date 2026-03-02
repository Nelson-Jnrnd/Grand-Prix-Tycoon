namespace GrandPrixTycoon.Domain.Management.Contracts
{
    public abstract class ContractTerms
    {
        protected ContractTerms(Guid id, string name, ClauseParty invokedBy, Condition condition)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Terms must have a name.", nameof(name));

            Condition = condition ?? throw new ArgumentNullException(nameof(condition));
            Id = id == Guid.Empty ? Guid.NewGuid() : id;
            Name = name.Trim();
            InvokedBy = invokedBy;
        }

        public Guid Id { get; }
        public string Name { get; }
        public ClauseParty InvokedBy { get; }
        public Condition Condition { get; }
    }
}
