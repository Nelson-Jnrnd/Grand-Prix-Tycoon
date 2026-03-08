namespace GrandPrixTycoon.Domain.ChampionshipRules;

/// <summary>
/// A named weekend format describing the sessions that make up a race weekend.
/// </summary>
public sealed record WeekendFormat(
    string Key,
    string DisplayName,
    IReadOnlyList<SessionDefinition> Sessions);
