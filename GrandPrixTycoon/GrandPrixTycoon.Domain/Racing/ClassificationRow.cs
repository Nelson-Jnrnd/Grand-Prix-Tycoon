namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// A row in the race classification table with full resolution of driver/team/entry info.
    /// </summary>
    public sealed record ClassificationRow(
        int ResultId,
        string PositionText,
        int? PositionNum,
        Guid? DriverId,
        string DriverName,
        int? TeamId,
        string TeamName,
        string? CarNumber,
        bool IsPolePosition,
        bool IsFastestLap,
        string? Status);
}
