namespace GrandPrixTycoon.Domain.Management.Contracts
{
    public sealed class Contract
    {
        private readonly List<ExitClause> _exitClauses = new();
        private readonly List<BonusClause> _bonusClauses = new();
        private ExtensionClause? _extensionClause;

        public Contract(
            Guid id,
            int teamId,
            string teamName,
            long? personPageId,
            string personName,
            string role,
            DateOnly startDate,
            DateOnly endDate,
            decimal salaryPerYear)
        {
            if (string.IsNullOrWhiteSpace(teamName))
                throw new ArgumentException("Team name must be provided.", nameof(teamName));
            if (string.IsNullOrWhiteSpace(personName))
                throw new ArgumentException("Person name must be provided.", nameof(personName));
            if (string.IsNullOrWhiteSpace(role))
                throw new ArgumentException("Role must be provided.", nameof(role));
            if (startDate > endDate)
                throw new ArgumentException("Start date must be before or equal to end date.");
            if (salaryPerYear <= 0)
                throw new ArgumentOutOfRangeException(nameof(salaryPerYear), "Salary per year must be positive.");

            Id = id == Guid.Empty ? Guid.NewGuid() : id;
            TeamId = teamId;
            TeamName = teamName.Trim();
            PersonPageId = personPageId;
            PersonName = personName.Trim();
            Role = role.Trim();
            StartDate = startDate;
            EndDate = endDate;
            SalaryPerYear = salaryPerYear;
        }

        public Contract(
            int teamId,
            string teamName,
            long? personPageId,
            string personName,
            string role,
            DateOnly startDate,
            DateOnly endDate,
            decimal salaryPerYear)
            : this(Guid.NewGuid(), teamId, teamName, personPageId, personName, role, startDate, endDate, salaryPerYear)
        {
        }

        public Guid Id { get; }
        public int TeamId { get; }
        public string TeamName { get; }
        public long? PersonPageId { get; }
        public string PersonName { get; }
        public string Role { get; }
        public DateOnly StartDate { get; }
        public DateOnly EndDate { get; private set; }
        public decimal SalaryPerYear { get; private set; }

        public IReadOnlyCollection<ExitClause> ExitClauses => _exitClauses.AsReadOnly();
        public IReadOnlyCollection<BonusClause> BonusClauses => _bonusClauses.AsReadOnly();
        public ExtensionClause? ExtensionClause => _extensionClause;

        public ExitClause AddExitClause(string name, ClauseParty invokedBy, Condition condition, int noticePeriodMonths)
        {
            var clause = new ExitClause(name, invokedBy, condition, noticePeriodMonths);
            _exitClauses.Add(clause);
            return clause;
        }

        public bool RemoveExitClause(Guid id)
        {
            var clause = _exitClauses.FirstOrDefault(c => c.Id == id);
            if (clause is null) return false;
            _exitClauses.Remove(clause);
            return true;
        }

        public BonusClause AddBonusClause(string name, ClauseParty invokedBy, Condition condition, decimal amount)
        {
            var clause = new BonusClause(name, invokedBy, condition, amount);
            _bonusClauses.Add(clause);
            return clause;
        }

        public bool RemoveBonusClause(Guid id)
        {
            var clause = _bonusClauses.FirstOrDefault(c => c.Id == id);
            if (clause is null) return false;
            _bonusClauses.Remove(clause);
            return true;
        }

        public ExtensionClause SetExtensionClause(string name, ClauseParty invokedBy, Condition condition, DateOnly extendedEndDate, OptionType optionType)
        {
            _extensionClause = new ExtensionClause(name, invokedBy, condition, extendedEndDate, optionType);
            return _extensionClause;
        }

        public void RemoveExtensionClause() => _extensionClause = null;

        public void Renew(DateOnly newEndDate, decimal newSalaryPerYear)
        {
            if (newEndDate <= StartDate)
                throw new ArgumentException("New end date must be after the start date.", nameof(newEndDate));
            if (newSalaryPerYear <= 0)
                throw new ArgumentOutOfRangeException(nameof(newSalaryPerYear), "Salary per year must be positive.");

            EndDate = newEndDate;
            SalaryPerYear = newSalaryPerYear;
        }

        public void LoadExitClause(ExitClause clause)
        {
            if (clause is null) throw new ArgumentNullException(nameof(clause));
            _exitClauses.Add(clause);
        }

        public void LoadBonusClause(BonusClause clause)
        {
            if (clause is null) throw new ArgumentNullException(nameof(clause));
            _bonusClauses.Add(clause);
        }

        public void LoadExtensionClause(ExtensionClause clause)
        {
            _extensionClause = clause;
        }
    }
}
