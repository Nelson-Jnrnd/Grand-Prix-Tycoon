using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Domain.Management.Finance;

namespace GrandPrixTycoon.Application.Game.Finance;

public static class SeriesEconomyProfiles
{
    private static readonly Dictionary<string, SeriesEconomyProfile> Profiles = new(StringComparer.OrdinalIgnoreCase)
    {
        [SeriesSlug.F1] = new SeriesEconomyProfile(
            SeriesSlug: SeriesSlug.F1,
            TopTeamBudget: 145_000_000m,
            MidfieldBudget: 120_000_000m,
            BackmarkerBudget: 100_000_000m,
            TopTeamSponsorMonthly: 5_000_000m,
            MidfieldSponsorMonthly: 3_000_000m,
            BackmarkerSponsorMonthly: 1_500_000m,
            RaceWeekendCostPerEvent: 2_500_000m,
            MonthlyOperatingCost: 3_000_000m),

        [SeriesSlug.F2] = new SeriesEconomyProfile(
            SeriesSlug: SeriesSlug.F2,
            TopTeamBudget: 15_000_000m,
            MidfieldBudget: 10_000_000m,
            BackmarkerBudget: 7_000_000m,
            TopTeamSponsorMonthly: 400_000m,
            MidfieldSponsorMonthly: 250_000m,
            BackmarkerSponsorMonthly: 120_000m,
            RaceWeekendCostPerEvent: 200_000m,
            MonthlyOperatingCost: 300_000m),

        [SeriesSlug.F3] = new SeriesEconomyProfile(
            SeriesSlug: SeriesSlug.F3,
            TopTeamBudget: 8_000_000m,
            MidfieldBudget: 5_500_000m,
            BackmarkerBudget: 3_500_000m,
            TopTeamSponsorMonthly: 200_000m,
            MidfieldSponsorMonthly: 120_000m,
            BackmarkerSponsorMonthly: 60_000m,
            RaceWeekendCostPerEvent: 100_000m,
            MonthlyOperatingCost: 150_000m),

        [SeriesSlug.FormulaE] = new SeriesEconomyProfile(
            SeriesSlug: SeriesSlug.FormulaE,
            TopTeamBudget: 30_000_000m,
            MidfieldBudget: 22_000_000m,
            BackmarkerBudget: 15_000_000m,
            TopTeamSponsorMonthly: 800_000m,
            MidfieldSponsorMonthly: 500_000m,
            BackmarkerSponsorMonthly: 250_000m,
            RaceWeekendCostPerEvent: 500_000m,
            MonthlyOperatingCost: 600_000m),

        [SeriesSlug.IndyCar] = new SeriesEconomyProfile(
            SeriesSlug: SeriesSlug.IndyCar,
            TopTeamBudget: 25_000_000m,
            MidfieldBudget: 18_000_000m,
            BackmarkerBudget: 12_000_000m,
            TopTeamSponsorMonthly: 700_000m,
            MidfieldSponsorMonthly: 400_000m,
            BackmarkerSponsorMonthly: 200_000m,
            RaceWeekendCostPerEvent: 400_000m,
            MonthlyOperatingCost: 500_000m),
    };

    private static readonly SeriesEconomyProfile Default = new(
        "default", 20_000_000m, 14_000_000m, 8_000_000m,
        500_000m, 300_000m, 150_000m, 300_000m, 400_000m);

    public static SeriesEconomyProfile GetProfile(string? seriesSlug) =>
        seriesSlug is not null && Profiles.TryGetValue(seriesSlug, out var p) ? p : Default;
}
