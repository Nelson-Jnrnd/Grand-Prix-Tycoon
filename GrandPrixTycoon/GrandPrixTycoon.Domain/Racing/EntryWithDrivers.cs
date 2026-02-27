namespace GrandPrixTycoon.Domain.Racing
{
    public sealed record EntryWithDrivers(
        int EntryId,
        string? CarNumber,
        int? TeamId,
        string TeamDisplayName,
        IReadOnlyList<EntryDriverInfo> Drivers);

    public sealed record EntryDriverInfo(
        long? PageId,
        string DriverName,
        string? Position);
}
