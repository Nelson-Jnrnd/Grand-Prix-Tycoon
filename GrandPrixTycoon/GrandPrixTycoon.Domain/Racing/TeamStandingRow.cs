namespace GrandPrixTycoon.Domain.Racing
{
    public sealed record TeamStandingRow(
        int Rank,
        int? TeamId,
        string TeamName,
        decimal Points,
        int Wins,
        int Podiums,
        int Finishes,
        int NonClassified);
}
