namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Represents a single race result row for a driver in the Results tab.
    /// </summary>
    public sealed record DriverResultRow(
        int ResultId,
        int RaceId,
        string RaceName,
        int Round,
        int SeasonId,
        int Year,
        int SeriesId,
        string SeriesName,
        int? TeamId,
        string? TeamName,
        string PositionText,
        int? PositionNum,
        bool IsPolePosition,
        bool IsFastestLap,
        string? Status);
}
