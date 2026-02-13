namespace GrandPrixTycoon.Domain.Racing
{
    public sealed record DriverAssignment(
        int Id,
        int EntryId,
        Guid? DriverId,
        string? DriverName,
        string? Position,
        decimal? Points);
}
