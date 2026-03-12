namespace GrandPrixTycoon.Domain.ChampionshipRules;

/// <summary>
/// Links a series slug and year range to a default weekend format and scoring profiles.
/// </summary>
public sealed record SeasonRulesProfile(
    string ProfileKey,
    string SeriesSlug,
    int FromYear,
    int ToYear,
    string DefaultWeekendFormatKey,
    IReadOnlyList<SessionType> ChampionshipSessions,
    TeamPointsPolicy TeamPointsPolicy,
    bool SupportsAmendments);
