using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Application.Contracts
{
    public sealed record ExitClauseDto(Guid Id, string Name, Party InvokedBy, int NoticePeriodMonths);

    public sealed record ContractDto(Guid Id, DateOnly StartDate, DateOnly EndDate, decimal SalaryPerYear, Party PartyA, Party PartyB, IReadOnlyList<ExitClauseDto> ExitClauses)
    {
        public static ContractDto FromDomain(Contract contract) =>
            new(contract.Id,
                contract.StartDate,
                contract.EndDate,
                contract.SalaryPerYear,
                contract.PartyA,
                contract.PartyB,
                contract.ExitClauses
                    .Select(c => new ExitClauseDto(c.Id, c.Name, c.InvokedBy, c.NoticePeriodMonths))
                    .ToList());
    }
}
