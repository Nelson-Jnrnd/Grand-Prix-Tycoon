namespace GrandPrixTycoon.Domain.Racing
{
    /// <summary>
    /// Represents a recent race result for the driver's "form" display (last N races).
    /// </summary>
    public sealed record DriverFormRow(
        int RaceId,
        string RaceName,
        int Round,
        string PositionText,
        int? TeamId,
        string? TeamName);
}
