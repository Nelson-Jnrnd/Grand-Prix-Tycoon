namespace GrandPrixTycoon.Domain.Championship;

/// <summary>
/// Records that a specific race round has been completed in the active championship.
/// </summary>
public sealed record CompletedRace(
    int Round,
    int RaceId,
    string RaceName,
    DateTimeOffset CompletedAt);
