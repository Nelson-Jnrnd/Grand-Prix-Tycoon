using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Application.Contracts
{
    public sealed record ExitClauseDto(Guid Id, string Name, ClauseParty InvokedBy, int NoticePeriodMonths);

    public sealed record ContractDto(
        Guid Id,
        int TeamId,
        string TeamName,
        long? PersonPageId,
        string PersonName,
        string Role,
        DateOnly StartDate,
        DateOnly EndDate,
        decimal SalaryPerYear,
        IReadOnlyList<ExitClauseDto> ExitClauses)
    {
        public static ContractDto FromDomain(Contract contract) =>
            new(contract.Id,
                contract.TeamId,
                contract.TeamName,
                contract.PersonPageId,
                contract.PersonName,
                contract.Role,
                contract.StartDate,
                contract.EndDate,
                contract.SalaryPerYear,
                contract.ExitClauses
                    .Select(c => new ExitClauseDto(c.Id, c.Name, c.InvokedBy, c.NoticePeriodMonths))
                    .ToList());
    }
}
