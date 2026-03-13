using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Domain.Management.Finance;
using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Application.Game.Staff;

public static class StaffSalaryProfiles
{
    private sealed record SalaryRange(decimal Top, decimal Mid, decimal Back);

    private static readonly Dictionary<string, Dictionary<StaffRole, SalaryRange>> Profiles = new(StringComparer.OrdinalIgnoreCase)
    {
        [SeriesSlug.F1] = new()
        {
            [StaffRole.TeamPrincipal] = new(5_000_000m, 2_500_000m, 1_200_000m),
            [StaffRole.TechnicalDirector] = new(3_000_000m, 1_500_000m, 800_000m),
            [StaffRole.ChiefDesigner] = new(2_400_000m, 1_250_000m, 700_000m),
            [StaffRole.ChiefAero] = new(2_600_000m, 1_300_000m, 750_000m),
            [StaffRole.HeadOfVehiclePerformance] = new(2_200_000m, 1_100_000m, 650_000m),
            [StaffRole.ChiefEngineer] = new(2_000_000m, 1_000_000m, 500_000m),
            [StaffRole.SportingDirector] = new(1_500_000m, 800_000m, 400_000m),
            [StaffRole.TalentScout] = new(800_000m, 400_000m, 200_000m),
        },
        [SeriesSlug.F2] = new()
        {
            [StaffRole.TeamPrincipal] = new(500_000m, 300_000m, 150_000m),
            [StaffRole.TechnicalDirector] = new(400_000m, 220_000m, 120_000m),
            [StaffRole.ChiefDesigner] = new(320_000m, 180_000m, 100_000m),
            [StaffRole.ChiefAero] = new(330_000m, 190_000m, 105_000m),
            [StaffRole.HeadOfVehiclePerformance] = new(340_000m, 190_000m, 110_000m),
            [StaffRole.ChiefEngineer] = new(300_000m, 160_000m, 90_000m),
            [StaffRole.SportingDirector] = new(250_000m, 140_000m, 80_000m),
            [StaffRole.TalentScout] = new(150_000m, 80_000m, 50_000m),
        },
        [SeriesSlug.F3] = new()
        {
            [StaffRole.TeamPrincipal] = new(300_000m, 180_000m, 100_000m),
            [StaffRole.TechnicalDirector] = new(250_000m, 140_000m, 80_000m),
            [StaffRole.ChiefDesigner] = new(190_000m, 110_000m, 60_000m),
            [StaffRole.ChiefAero] = new(200_000m, 115_000m, 65_000m),
            [StaffRole.HeadOfVehiclePerformance] = new(210_000m, 120_000m, 70_000m),
            [StaffRole.ChiefEngineer] = new(200_000m, 110_000m, 65_000m),
            [StaffRole.SportingDirector] = new(150_000m, 90_000m, 55_000m),
            [StaffRole.TalentScout] = new(100_000m, 60_000m, 35_000m),
        },
        [SeriesSlug.FormulaE] = new()
        {
            [StaffRole.TeamPrincipal] = new(1_500_000m, 800_000m, 400_000m),
            [StaffRole.TechnicalDirector] = new(1_200_000m, 600_000m, 300_000m),
            [StaffRole.ChiefDesigner] = new(950_000m, 480_000m, 250_000m),
            [StaffRole.ChiefAero] = new(1_000_000m, 500_000m, 260_000m),
            [StaffRole.HeadOfVehiclePerformance] = new(900_000m, 450_000m, 230_000m),
            [StaffRole.ChiefEngineer] = new(800_000m, 400_000m, 200_000m),
            [StaffRole.SportingDirector] = new(600_000m, 300_000m, 150_000m),
            [StaffRole.TalentScout] = new(300_000m, 150_000m, 80_000m),
        },
        [SeriesSlug.IndyCar] = new()
        {
            [StaffRole.TeamPrincipal] = new(1_200_000m, 600_000m, 300_000m),
            [StaffRole.TechnicalDirector] = new(1_000_000m, 500_000m, 250_000m),
            [StaffRole.ChiefDesigner] = new(760_000m, 380_000m, 190_000m),
            [StaffRole.ChiefAero] = new(780_000m, 390_000m, 195_000m),
            [StaffRole.HeadOfVehiclePerformance] = new(740_000m, 370_000m, 185_000m),
            [StaffRole.ChiefEngineer] = new(700_000m, 350_000m, 180_000m),
            [StaffRole.SportingDirector] = new(500_000m, 260_000m, 130_000m),
            [StaffRole.TalentScout] = new(250_000m, 130_000m, 70_000m),
        },
    };

    private static readonly Dictionary<StaffRole, SalaryRange> DefaultSalaries = new()
    {
        [StaffRole.TeamPrincipal] = new(800_000m, 400_000m, 200_000m),
        [StaffRole.TechnicalDirector] = new(600_000m, 300_000m, 150_000m),
        [StaffRole.ChiefDesigner] = new(500_000m, 260_000m, 130_000m),
        [StaffRole.ChiefAero] = new(520_000m, 270_000m, 135_000m),
        [StaffRole.HeadOfVehiclePerformance] = new(500_000m, 260_000m, 130_000m),
        [StaffRole.ChiefEngineer] = new(400_000m, 200_000m, 100_000m),
        [StaffRole.SportingDirector] = new(300_000m, 160_000m, 80_000m),
        [StaffRole.TalentScout] = new(200_000m, 100_000m, 50_000m),
    };

    public static decimal GetAnnualSalary(string? seriesSlug, StaffRole role, TeamFinancialTier tier)
    {
        var roles = seriesSlug is not null && Profiles.TryGetValue(seriesSlug, out var p) ? p : DefaultSalaries;
        if (!roles.TryGetValue(role, out var range))
            range = new SalaryRange(300_000m, 150_000m, 80_000m);

        return tier switch
        {
            TeamFinancialTier.TopTeam => range.Top,
            TeamFinancialTier.Backmarker => range.Back,
            _ => range.Mid
        };
    }
}
