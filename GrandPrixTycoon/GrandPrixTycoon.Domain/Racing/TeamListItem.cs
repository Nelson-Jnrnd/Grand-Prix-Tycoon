namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Represents a team row in the Team Index page with aggregated data.
    /// </summary>
    public sealed record TeamListItem(
        int? TeamId,
        string? TeamNorm,
        string TeamName,
        string? Country,
        string? Base,
        string? PhotoUrl,
        int? LastSeenYear,
        int CurrentSeasonEntries,
        int CurrentSeasonWins,
        int CurrentSeasonPodiums);
}
