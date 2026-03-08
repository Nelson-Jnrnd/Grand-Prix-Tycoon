using GrandPrixTycoon.Domain.ChampionshipRules;

namespace GrandPrixTycoon.Application.Game.Rules;

/// <summary>
/// All curated scoring profiles, indexed by key for lookup.
/// </summary>
public static class ScoringProfiles
{
    public static readonly ScoringProfile F1Standard = new(
        "f1-standard", "F1 Standard (2010+)",
        [25, 18, 15, 12, 10, 8, 6, 4, 2, 1]);

    public static readonly ScoringProfile F1Pre2010 = new(
        "f1-pre2010", "F1 Pre-2010",
        [10, 8, 6, 5, 4, 3, 2, 1]);

    public static readonly ScoringProfile F1Sprint = new(
        "f1-sprint", "F1 Sprint",
        [8, 7, 6, 5, 4, 3, 2, 1]);

    public static readonly ScoringProfile F2Feature = new(
        "f2-feature", "F2 Feature Race",
        [25, 18, 15, 12, 10, 8, 6, 4, 2, 1]);

    public static readonly ScoringProfile F2Sprint = new(
        "f2-sprint", "F2 Sprint Race",
        [10, 8, 6, 5, 4, 3, 2, 1]);

    public static readonly ScoringProfile F3Feature = new(
        "f3-feature", "F3 Feature Race",
        [25, 18, 15, 12, 10, 8, 6, 4, 2, 1]);

    public static readonly ScoringProfile F3Sprint = new(
        "f3-sprint", "F3 Sprint Race",
        [10, 8, 6, 5, 4, 3, 2, 1]);

    public static readonly ScoringProfile FeStandard = new(
        "fe-standard", "Formula E Standard",
        [25, 18, 15, 12, 10, 8, 6, 4, 2, 1]);

    public static readonly ScoringProfile IndyCarStandard = new(
        "indycar-standard", "IndyCar Standard",
        [50, 40, 35, 32, 30, 28, 26, 24, 22, 20, 19, 18, 17, 16, 15, 14, 13, 12, 11, 10,
         9, 8, 7, 6, 5, 5, 5, 5, 5, 5, 5, 5, 5]);

    public static readonly IReadOnlyDictionary<string, ScoringProfile> All =
        new Dictionary<string, ScoringProfile>(StringComparer.OrdinalIgnoreCase)
        {
            [F1Standard.Key] = F1Standard,
            [F1Pre2010.Key] = F1Pre2010,
            [F1Sprint.Key] = F1Sprint,
            [F2Feature.Key] = F2Feature,
            [F2Sprint.Key] = F2Sprint,
            [F3Feature.Key] = F3Feature,
            [F3Sprint.Key] = F3Sprint,
            [FeStandard.Key] = FeStandard,
            [IndyCarStandard.Key] = IndyCarStandard,
        };
}
