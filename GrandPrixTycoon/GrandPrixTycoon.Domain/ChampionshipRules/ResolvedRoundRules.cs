namespace GrandPrixTycoon.Domain.ChampionshipRules;

/// <summary>
/// The fully resolved rules for a specific round:
/// the weekend format and the scoring profiles for each scored session.
/// </summary>
public sealed record ResolvedRoundRules(
    WeekendFormat WeekendFormat,
    IReadOnlyDictionary<SessionType, ScoringProfile> ScoringBySession);
