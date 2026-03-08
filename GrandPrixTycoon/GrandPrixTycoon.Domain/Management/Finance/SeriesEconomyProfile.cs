namespace GrandPrixTycoon.Domain.Management.Finance;

public sealed record SeriesEconomyProfile(
    string SeriesSlug,
    decimal TopTeamBudget,
    decimal MidfieldBudget,
    decimal BackmarkerBudget,
    decimal TopTeamSponsorMonthly,
    decimal MidfieldSponsorMonthly,
    decimal BackmarkerSponsorMonthly,
    decimal RaceWeekendCostPerEvent,
    decimal MonthlyOperatingCost)
{
    public decimal GetBudget(TeamFinancialTier tier) => tier switch
    {
        TeamFinancialTier.TopTeam => TopTeamBudget,
        TeamFinancialTier.Midfield => MidfieldBudget,
        TeamFinancialTier.Backmarker => BackmarkerBudget,
        _ => MidfieldBudget
    };

    public decimal GetSponsorMonthly(TeamFinancialTier tier) => tier switch
    {
        TeamFinancialTier.TopTeam => TopTeamSponsorMonthly,
        TeamFinancialTier.Midfield => MidfieldSponsorMonthly,
        TeamFinancialTier.Backmarker => BackmarkerSponsorMonthly,
        _ => MidfieldSponsorMonthly
    };
}
