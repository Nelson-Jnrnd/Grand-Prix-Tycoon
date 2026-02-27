namespace GrandPrixTycoon.Domain.Racing
{
    public sealed record DriverStandingRow(
        int Rank,
        long? PageId,
        string DriverName,
        decimal Points,
        int Wins,
        int Podiums,
        int Finishes,
        int NonClassified);
}
