namespace GrandPrixTycoon.Domain.Championship;

/// <summary>
/// A single driver's result in a completed championship race.
/// </summary>
public sealed record DriverRaceResult(
    int Round,
    long? DriverPageId,
    string DriverName,
    int? TeamId,
    string TeamName,
    int FinishPosition,
    decimal PointsAwarded,
    bool IsClassified);
