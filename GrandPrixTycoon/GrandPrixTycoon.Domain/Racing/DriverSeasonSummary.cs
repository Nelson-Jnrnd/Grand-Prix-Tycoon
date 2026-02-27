namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Represents aggregated statistics for a driver in a specific season.
    /// </summary>
    public sealed record DriverSeasonSummary(
        int SeasonId,
        int Year,
        int SeriesId,
        string SeriesName,
        int? ChampionshipPosition,
        int Starts,
        int Wins,
        int Podiums,
        int Poles,
        int FastestLaps,
        int Finishes,
        int NonClassified,
        decimal Points);
}
