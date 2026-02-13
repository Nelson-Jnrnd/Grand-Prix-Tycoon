namespace GrandPrixTycoon.Domain.Racing
{
    public sealed record RaceResult(
        int Id,
        int RaceId,
        Guid? DriverId,
        string? DriverName,
        string Position,
        bool IsPolePosition,
        bool IsFastestLap,
        string? Status);
}
