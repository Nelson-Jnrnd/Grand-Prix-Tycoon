using GrandPrixTycoon.Domain.ChampionshipRules;

namespace GrandPrixTycoon.Application.Game.Rules;

/// <summary>
/// Curated season-era rules profiles defining which rules apply
/// for which series and year range.
/// </summary>
public static class SeasonRulesProfiles
{
    public static readonly IReadOnlyList<SeasonRulesProfile> All =
    [
        // F1 2003-2009: standard weekend, pre-2010 scoring (10-8-6-5-4-3-2-1)
        new SeasonRulesProfile(
            "f1-2003-2009",
            SeriesSlug.F1,
            2003,
            2009,
            "f1-standard",
            [SessionType.FeatureRace],
            TeamPointsPolicy.SumAllDrivers,
            SupportsAmendments: false),

        // F1 2010-2020: standard weekend, modern scoring (25-18-15-...)
        new SeasonRulesProfile(
            "f1-2010-2020",
            SeriesSlug.F1,
            2010,
            2020,
            "f1-standard",
            [SessionType.FeatureRace],
            TeamPointsPolicy.SumAllDrivers,
            SupportsAmendments: false),

        // F1 2021+: standard weekend default (with sprint overrides per round)
        new SeasonRulesProfile(
            "f1-2021+",
            SeriesSlug.F1,
            2021,
            2099,
            "f1-standard",
            [SessionType.FeatureRace],
            TeamPointsPolicy.SumAllDrivers,
            SupportsAmendments: false),

        // F2 2017+
        new SeasonRulesProfile(
            "f2-2017+",
            SeriesSlug.F2,
            2017,
            2099,
            "f2-standard",
            [SessionType.SprintRace, SessionType.FeatureRace],
            TeamPointsPolicy.SumAllDrivers,
            SupportsAmendments: false),

        // F3 2019+
        new SeasonRulesProfile(
            "f3-2019+",
            SeriesSlug.F3,
            2019,
            2099,
            "f3-standard",
            [SessionType.SprintRace, SessionType.FeatureRace],
            TeamPointsPolicy.SumAllDrivers,
            SupportsAmendments: false),

        // Formula E 2014+
        new SeasonRulesProfile(
            "fe-2014+",
            SeriesSlug.FormulaE,
            2014,
            2099,
            "fe-standard",
            [SessionType.FeatureRace],
            TeamPointsPolicy.SumAllDrivers,
            SupportsAmendments: false),

        // IndyCar 2000+
        new SeasonRulesProfile(
            "indycar-2000+",
            SeriesSlug.IndyCar,
            2000,
            2099,
            "indycar-standard",
            [SessionType.FeatureRace],
            TeamPointsPolicy.SumAllDrivers,
            SupportsAmendments: false),
    ];
}
