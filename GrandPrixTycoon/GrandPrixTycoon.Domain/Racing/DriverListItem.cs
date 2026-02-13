namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Represents a driver row in the Driver Index page with aggregated data.
    /// </summary>
    public sealed record DriverListItem(
        Guid? DriverId,
        string DriverName,
        string? Nationality,
        string? BirthDate,
        string? PhotoUrl,
        string? CarNumber,
        string? CurrentTeamName,
        int? CurrentTeamId,
        int? LastSeenYear,
        int CurrentSeasonWins,
        int CurrentSeasonPodiums,
        int CurrentSeasonStarts);
}
