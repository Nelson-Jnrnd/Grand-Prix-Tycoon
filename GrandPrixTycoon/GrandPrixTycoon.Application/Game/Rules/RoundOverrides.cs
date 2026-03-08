using GrandPrixTycoon.Domain.ChampionshipRules;

namespace GrandPrixTycoon.Application.Game.Rules;

/// <summary>
/// Curated round-level overrides (e.g. F1 sprint rounds).
/// Extensible: add more years/series as needed.
/// </summary>
public static class RoundOverrides
{
    public static readonly IReadOnlyList<RoundOverride> All =
    [
        // F1 2024 sprint rounds
        new RoundOverride(SeriesSlug.F1, 2024, 4, "f1-sprint"),
        new RoundOverride(SeriesSlug.F1, 2024, 6, "f1-sprint"),
        new RoundOverride(SeriesSlug.F1, 2024, 9, "f1-sprint"),
        new RoundOverride(SeriesSlug.F1, 2024, 11, "f1-sprint"),
        new RoundOverride(SeriesSlug.F1, 2024, 19, "f1-sprint"),
        new RoundOverride(SeriesSlug.F1, 2024, 21, "f1-sprint"),

        // F1 2025 sprint rounds
        new RoundOverride(SeriesSlug.F1, 2025, 3, "f1-sprint"),
        new RoundOverride(SeriesSlug.F1, 2025, 5, "f1-sprint"),
        new RoundOverride(SeriesSlug.F1, 2025, 6, "f1-sprint"),
        new RoundOverride(SeriesSlug.F1, 2025, 8, "f1-sprint"),
        new RoundOverride(SeriesSlug.F1, 2025, 19, "f1-sprint"),
        new RoundOverride(SeriesSlug.F1, 2025, 21, "f1-sprint"),
    ];
}
