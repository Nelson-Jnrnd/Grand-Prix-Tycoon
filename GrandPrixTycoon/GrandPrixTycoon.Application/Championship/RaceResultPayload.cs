namespace GrandPrixTycoon.Application.Championship;

/// <summary>
/// Input payload for applying a completed race result to the championship state.
/// Points are pre-awarded by the caller — this system does not own scoring rules.
/// </summary>
public sealed record RaceResultPayload(
    int Round,
    int RaceId,
    string RaceName,
    IReadOnlyList<DriverResultEntry> Results);

/// <summary>
/// A single driver's result within a race result payload.
/// </summary>
public sealed record DriverResultEntry(
    long? DriverPageId,
    string DriverName,
    int? TeamId,
    string TeamName,
    int FinishPosition,
    decimal PointsAwarded,
    bool IsClassified);
