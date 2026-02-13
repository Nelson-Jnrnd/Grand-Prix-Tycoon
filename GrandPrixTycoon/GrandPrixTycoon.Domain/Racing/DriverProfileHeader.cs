namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Represents the header information for a driver profile page.
    /// </summary>
    public sealed record DriverProfileHeader(
        Guid? DriverId,
        int? DatabaseId,
        int? PageId,
        string DriverName,
        string? FirstName,
        string? LastName,
        string? Nationality,
        string? BirthDate,
        string? PhotoUrl,
        string? CarNumber,
        string? CurrentTeamName,
        int? CurrentTeamId,
        int? CurrentSeasonId);
}
