using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Application.Game.Staff;

public static class StaffStructureProfiles
{
    private static readonly Dictionary<string, TeamStaffStructure> Profiles = new(StringComparer.OrdinalIgnoreCase)
    {
        [SeriesSlug.F1] = new TeamStaffStructure(
            SeriesSlug.F1,
            RequiredRoles: [StaffRole.TechnicalDirector, StaffRole.ChiefEngineer, StaffRole.SportingDirector],
            OptionalRoles: [StaffRole.TeamPrincipal, StaffRole.TalentScout]),

        [SeriesSlug.F2] = new TeamStaffStructure(
            SeriesSlug.F2,
            RequiredRoles: [StaffRole.TechnicalDirector, StaffRole.ChiefEngineer],
            OptionalRoles: [StaffRole.SportingDirector]),

        [SeriesSlug.F3] = new TeamStaffStructure(
            SeriesSlug.F3,
            RequiredRoles: [StaffRole.ChiefEngineer],
            OptionalRoles: [StaffRole.TechnicalDirector]),

        [SeriesSlug.FormulaE] = new TeamStaffStructure(
            SeriesSlug.FormulaE,
            RequiredRoles: [StaffRole.TechnicalDirector, StaffRole.ChiefEngineer, StaffRole.SportingDirector],
            OptionalRoles: [StaffRole.TalentScout]),

        [SeriesSlug.IndyCar] = new TeamStaffStructure(
            SeriesSlug.IndyCar,
            RequiredRoles: [StaffRole.TechnicalDirector, StaffRole.ChiefEngineer],
            OptionalRoles: [StaffRole.SportingDirector, StaffRole.TalentScout]),
    };

    private static readonly TeamStaffStructure Default = new(
        "default",
        RequiredRoles: [StaffRole.TechnicalDirector, StaffRole.ChiefEngineer],
        OptionalRoles: []);

    public static TeamStaffStructure GetStructure(string? seriesSlug) =>
        seriesSlug is not null && Profiles.TryGetValue(seriesSlug, out var s) ? s : Default;
}
