namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Represents the header information for a team profile page.
    /// </summary>
    public sealed record TeamProfileHeader(
        int? TeamId,
        string? TeamNorm,
        string TeamName,
        string? Country,
        string? Base,
        string? PhotoUrl,
        int? CurrentSeasonId,
        int CurrentSeasonWins,
        int CurrentSeasonPodiums);
}
