namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Represents an entry with its driver lineup for a team in a season.
    /// </summary>
    public sealed record TeamLineupEntry(
        int EntryId,
        string? CarNumber,
        IReadOnlyList<TeamLineupDriver> Drivers);

    /// <summary>
    /// Represents a driver in a team's lineup.
    /// </summary>
    public sealed record TeamLineupDriver(
        Guid? DriverId,
        string DriverName,
        string? Position);
}
