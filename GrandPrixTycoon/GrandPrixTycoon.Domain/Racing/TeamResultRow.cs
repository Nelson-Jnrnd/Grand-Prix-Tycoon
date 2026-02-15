namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Represents an aggregated race result row for a team in the Results tab.
    /// </summary>
    public sealed record TeamResultRow(
        int RaceId,
        string RaceName,
        int Round,
        int SeasonId,
        int Year,
        int SeriesId,
        string SeriesName,
        string? BestFinish,
        int? BestFinishNum,
        int PolesCount,
        int FastestLapsCount,
        int NonClassifiedCount,
        int TotalResults);
}
