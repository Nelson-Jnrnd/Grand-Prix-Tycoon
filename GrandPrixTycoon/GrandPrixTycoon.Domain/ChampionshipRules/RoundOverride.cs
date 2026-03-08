namespace GrandPrixTycoon.Domain.ChampionshipRules;

/// <summary>
/// Overrides the weekend format for a specific round in a specific season.
/// Used for e.g. F1 sprint rounds.
/// </summary>
public sealed record RoundOverride(
    string SeriesSlug,
    int Year,
    int Round,
    string WeekendFormatKey);
