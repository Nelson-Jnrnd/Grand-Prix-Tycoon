namespace GrandPrixTycoon.Domain.Racing
{
    public sealed record DriverStandingRow(
        int Rank,
        Guid? DriverId,
        string DriverName,
        decimal Points,
        int Wins,
        int Podiums,
        int Finishes,
        int NonClassified);
}
