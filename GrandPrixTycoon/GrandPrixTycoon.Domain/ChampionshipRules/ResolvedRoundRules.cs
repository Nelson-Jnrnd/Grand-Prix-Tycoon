namespace GrandPrixTycoon.Domain.ChampionshipRules;

/// <summary>
/// The fully resolved rules for a specific round:
/// the weekend format and the scoring profiles for each scored session.
/// </summary>
public sealed record ResolvedRoundRules(
    string ProfileKey,
    string SeriesSlug,
    int SeasonYear,
    int Round,
    string WeekendFormatKey,
    WeekendFormat WeekendFormat,
    IReadOnlyDictionary<SessionType, ScoringProfile> ScoringBySession,
    IReadOnlySet<SessionType> ChampionshipSessions,
    TeamPointsPolicy TeamPointsPolicy,
    bool SupportsAmendments);
