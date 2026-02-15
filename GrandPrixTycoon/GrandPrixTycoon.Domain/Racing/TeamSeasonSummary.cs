namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Represents aggregated statistics for a team in a specific season.
    /// </summary>
    public sealed record TeamSeasonSummary(
        int SeasonId,
        int Year,
        int SeriesId,
        string SeriesName,
        int EntriesCount,
        int Starts,
        int Wins,
        int Podiums,
        int Poles,
        int FastestLaps,
        int Finishes,
        int NonClassified);
}
