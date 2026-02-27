namespace GrandPrixTycoon.Domain.Racing
{
    public sealed record DriverAssignment(
        int Id,
        int EntryId,
        long? PageId,
        string? DriverName,
        string? Position,
        decimal? Points);
}
