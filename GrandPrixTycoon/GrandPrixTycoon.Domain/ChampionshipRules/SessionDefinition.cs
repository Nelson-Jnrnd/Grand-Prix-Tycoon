namespace GrandPrixTycoon.Domain.ChampionshipRules;

/// <summary>
/// Defines a single session within a weekend format.
/// </summary>
public sealed record SessionDefinition(
    SessionType Type,
    string Label,
    bool AwardsPoints,
    string? ScoringProfileKey);
