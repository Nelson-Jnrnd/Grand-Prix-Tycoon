using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Application.Game.Staff;

public static class StaffStructureProfiles
{
    private static readonly Dictionary<string, TeamStaffStructure> Profiles = new(StringComparer.OrdinalIgnoreCase)
    {
        [SeriesSlug.F1] = new TeamStaffStructure(
            SeriesSlug.F1,
            RequiredRoles:
            [
                StaffRole.TechnicalDirector,
                StaffRole.ChiefDesigner,
                StaffRole.ChiefAero,
                StaffRole.HeadOfVehiclePerformance,
                StaffRole.SportingDirector
            ],
            OptionalRoles: [StaffRole.TeamPrincipal, StaffRole.ChiefEngineer, StaffRole.TalentScout]),

        [SeriesSlug.F2] = new TeamStaffStructure(
            SeriesSlug.F2,
            RequiredRoles: [StaffRole.TechnicalDirector, StaffRole.HeadOfVehiclePerformance],
            OptionalRoles: [StaffRole.ChiefEngineer, StaffRole.SportingDirector, StaffRole.TalentScout]),

        [SeriesSlug.F3] = new TeamStaffStructure(
            SeriesSlug.F3,
            RequiredRoles: [StaffRole.HeadOfVehiclePerformance],
            OptionalRoles: [StaffRole.TechnicalDirector, StaffRole.ChiefEngineer]),

        [SeriesSlug.FormulaE] = new TeamStaffStructure(
            SeriesSlug.FormulaE,
            RequiredRoles:
            [
                StaffRole.TechnicalDirector,
                StaffRole.HeadOfVehiclePerformance,
                StaffRole.SportingDirector
            ],
            OptionalRoles: [StaffRole.ChiefEngineer, StaffRole.ChiefAero, StaffRole.TalentScout]),

        [SeriesSlug.IndyCar] = new TeamStaffStructure(
            SeriesSlug.IndyCar,
            RequiredRoles: [StaffRole.TechnicalDirector, StaffRole.HeadOfVehiclePerformance],
            OptionalRoles: [StaffRole.ChiefEngineer, StaffRole.SportingDirector, StaffRole.TalentScout]),
    };

    private static readonly TeamStaffStructure Default = new(
        "default",
        RequiredRoles: [StaffRole.TechnicalDirector, StaffRole.HeadOfVehiclePerformance],
        OptionalRoles: []);

    public static TeamStaffStructure GetStructure(string? seriesSlug) =>
        seriesSlug is not null && Profiles.TryGetValue(seriesSlug, out var s) ? s : Default;
}
