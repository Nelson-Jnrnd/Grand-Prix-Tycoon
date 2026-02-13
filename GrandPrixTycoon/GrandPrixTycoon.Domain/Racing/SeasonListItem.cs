namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Represents a season in the series overview list.
    /// </summary>
    public sealed record SeasonListItem(
        int Id,
        int Year,
        int? LatestRaceId,
        string? LatestRaceName);
}
