using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Infrastructure.Contracts.Json
{
    internal sealed class ContractRecord
    {
        public Guid Id { get; set; }
        public DateOnly StartDate { get; set; }
        public DateOnly EndDate { get; set; }
        public decimal SalaryPerYear { get; set; }
        public Party PartyA { get; set; }
        public Party PartyB { get; set; }
        public List<ExitClauseRecord> ExitClauses { get; set; } = [];
    }
}
