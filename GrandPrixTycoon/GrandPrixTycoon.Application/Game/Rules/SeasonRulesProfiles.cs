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
        new SeasonRulesProfile(SeriesSlug.F1, 2003, 2009, "f1-standard",
            new Dictionary<SessionType, string>
            {
                [SessionType.FeatureRace] = "f1-pre2010",
            }),

        // F1 2010-2020: standard weekend, modern scoring (25-18-15-...)
        new SeasonRulesProfile(SeriesSlug.F1, 2010, 2020, "f1-standard",
            new Dictionary<SessionType, string>
            {
                [SessionType.FeatureRace] = "f1-standard",
            }),

        // F1 2021+: standard weekend default (with sprint overrides per round)
        new SeasonRulesProfile(SeriesSlug.F1, 2021, 2099, "f1-standard",
            new Dictionary<SessionType, string>
            {
                [SessionType.FeatureRace] = "f1-standard",
                [SessionType.SprintRace] = "f1-sprint",
            }),

        // F2 2017+
        new SeasonRulesProfile(SeriesSlug.F2, 2017, 2099, "f2-standard",
            new Dictionary<SessionType, string>
            {
                [SessionType.FeatureRace] = "f2-feature",
                [SessionType.SprintRace] = "f2-sprint",
            }),

        // F3 2019+
        new SeasonRulesProfile(SeriesSlug.F3, 2019, 2099, "f3-standard",
            new Dictionary<SessionType, string>
            {
                [SessionType.FeatureRace] = "f3-feature",
                [SessionType.SprintRace] = "f3-sprint",
            }),

        // Formula E 2014+
        new SeasonRulesProfile(SeriesSlug.FormulaE, 2014, 2099, "fe-standard",
            new Dictionary<SessionType, string>
            {
                [SessionType.FeatureRace] = "fe-standard",
            }),

        // IndyCar 2000+
        new SeasonRulesProfile(SeriesSlug.IndyCar, 2000, 2099, "indycar-standard",
            new Dictionary<SessionType, string>
            {
                [SessionType.FeatureRace] = "indycar-standard",
            }),
    ];
}
