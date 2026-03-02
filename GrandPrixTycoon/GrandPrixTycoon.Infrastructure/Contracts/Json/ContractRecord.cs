namespace GrandPrixTycoon.Infrastructure.Contracts.Json
{
    [Obsolete("JSON contract persistence is replaced by SQLite.")]
    internal sealed class ContractRecord
    {
        public Guid Id { get; set; }
        public DateOnly StartDate { get; set; }
        public DateOnly EndDate { get; set; }
        public decimal SalaryPerYear { get; set; }
        public string PartyA { get; set; } = string.Empty;
        public string PartyB { get; set; } = string.Empty;
        public List<ExitClauseRecord> ExitClauses { get; set; } = [];
    }
}
