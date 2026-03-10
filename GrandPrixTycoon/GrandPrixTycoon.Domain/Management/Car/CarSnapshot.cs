namespace GrandPrixTycoon.Domain.Management.Car;

/// <summary>
/// Computed car performance derived from the team's current installed parts.
/// Not persisted — recalculated on demand from PartSpec data.
/// </summary>
public sealed record CarSnapshot(
    int TeamId,
    IReadOnlyDictionary<CarAttribute, int> Attributes,
    int OverallRating,
    int ReliabilityRating,
    IReadOnlyList<PartSpec> InstalledParts);
