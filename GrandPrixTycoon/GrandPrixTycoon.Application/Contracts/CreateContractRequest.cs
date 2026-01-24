using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Application.Contracts
{
    public sealed record CreateContractRequest(
        DateOnly StartDate,
        DateOnly EndDate,
        decimal SalaryPerYear,
        Party PartyA,
        Party PartyB);
}
