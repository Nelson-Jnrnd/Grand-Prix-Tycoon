namespace GrandPrixTycoon.Domain.Management.Contracts
{
    public sealed class Contract
    {
        private readonly List<ExitClause> _exitClauses = new();

        public Contract(Guid id, DateOnly startDate, DateOnly endDate, decimal salaryPerYear, Party partyA, Party partyB)
        {
            Id = id == Guid.Empty ? Guid.NewGuid() : id;
            StartDate = startDate;
            EndDate = endDate;
            SalaryPerYear = salaryPerYear;
            PartyA = partyA;
            PartyB = partyB;

            ValidateInvariants();
        }

        public Contract(DateOnly startDate, DateOnly endDate, decimal salaryPerYear, Party partyA, Party partyB)
            : this(Guid.NewGuid(), startDate, endDate, salaryPerYear, partyA, partyB)
        {
        }

        public Guid Id { get; }
        public DateOnly StartDate { get; }
        public DateOnly EndDate { get; }
        public decimal SalaryPerYear { get; }
        public Party PartyA { get; }
        public Party PartyB { get; }

        public IReadOnlyCollection<ExitClause> ExitClauses => _exitClauses.AsReadOnly();

        public ExitClause AddExitClause(string name, Party invokedBy, Condition condition, int noticePeriodMonths)
        {
            var clause = new ExitClause(name, invokedBy, condition, noticePeriodMonths);
            _exitClauses.Add(clause);
            return clause;
        }

        public bool RemoveExitClause(Guid id)
        {
            var clause = _exitClauses.FirstOrDefault(c => c.Id == id);
            if (clause is null)
                return false;

            _exitClauses.Remove(clause);
            return true;
        }

        internal void AddExitClause(ExitClause clause)
        {
            if (clause is null) throw new ArgumentNullException(nameof(clause));
            _exitClauses.Add(clause);
        }

        private void ValidateInvariants()
        {
            if (StartDate > EndDate)
                throw new ArgumentException("Start date must be before or equal to end date.");

            if (SalaryPerYear <= 0)
                throw new ArgumentOutOfRangeException(nameof(SalaryPerYear), "Salary per year must be positive.");

            if (PartyA == PartyB)
                throw new ArgumentException("PartyA and PartyB must be different.");

            if (PartyA != Party.Team && PartyA != Party.Employee)
                throw new ArgumentException("PartyA must be Team or Employee.", nameof(PartyA));

            if (PartyB != Party.Team && PartyB != Party.Employee)
                throw new ArgumentException("PartyB must be Team or Employee.", nameof(PartyB));
        }
    }
}
