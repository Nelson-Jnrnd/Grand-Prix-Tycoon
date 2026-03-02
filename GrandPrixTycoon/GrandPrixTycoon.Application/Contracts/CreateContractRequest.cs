namespace GrandPrixTycoon.Application.Contracts
{
    public sealed record CreateContractRequest(
        int TeamId,
        string TeamName,
        long? PersonPageId,
        string PersonName,
        string Role,
        DateOnly StartDate,
        DateOnly EndDate,
        decimal SalaryPerYear);
}
