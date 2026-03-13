using GrandPrixTycoon.Domain.Management.Finance;
using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Application.Game.Staff;

public sealed class StaffSkillGenerator
{
    // Per-role weight profiles: higher weight = skill is more relevant to this role
    private static readonly Dictionary<StaffRole, (CoreSkill[] PrimaryCoreSkills, DomainSkill[] PrimaryDomainSkills)> RoleProfiles = new()
    {
        [StaffRole.TeamPrincipal] = (
            [CoreSkill.Leadership, CoreSkill.Communication, CoreSkill.Composure],
            [DomainSkill.Operations, DomainSkill.Media, DomainSkill.Finance, DomainSkill.Branding]
        ),
        [StaffRole.TechnicalDirector] = (
            [CoreSkill.Analysis, CoreSkill.Creativity, CoreSkill.Discipline],
            [DomainSkill.Aerodynamics, DomainSkill.VehicleDynamics, DomainSkill.PowerUnit, DomainSkill.Simulation]
        ),
        [StaffRole.ChiefDesigner] = (
            [CoreSkill.Creativity, CoreSkill.Analysis, CoreSkill.Discipline],
            [DomainSkill.VehicleDynamics, DomainSkill.PowerUnit, DomainSkill.Simulation, DomainSkill.Aerodynamics]
        ),
        [StaffRole.ChiefAero] = (
            [CoreSkill.Creativity, CoreSkill.Analysis, CoreSkill.Composure],
            [DomainSkill.Aerodynamics, DomainSkill.Simulation, DomainSkill.VehicleDynamics]
        ),
        [StaffRole.HeadOfVehiclePerformance] = (
            [CoreSkill.Analysis, CoreSkill.Discipline, CoreSkill.Communication],
            [DomainSkill.VehicleDynamics, DomainSkill.Simulation, DomainSkill.Strategy, DomainSkill.Operations]
        ),
        [StaffRole.ChiefEngineer] = (
            [CoreSkill.Analysis, CoreSkill.Discipline, CoreSkill.Communication],
            [DomainSkill.VehicleDynamics, DomainSkill.Simulation, DomainSkill.Strategy, DomainSkill.Aerodynamics]
        ),
        [StaffRole.SportingDirector] = (
            [CoreSkill.Leadership, CoreSkill.Composure, CoreSkill.Communication],
            [DomainSkill.Strategy, DomainSkill.Operations, DomainSkill.Logistics]
        ),
        [StaffRole.TalentScout] = (
            [CoreSkill.Analysis, CoreSkill.Communication, CoreSkill.Creativity],
            [DomainSkill.Branding, DomainSkill.Media, DomainSkill.Operations]
        ),
    };

    public SkillSet Generate(StaffRole role, TeamFinancialTier tier, Random rng)
    {
        var (baseMin, baseMax) = tier switch
        {
            TeamFinancialTier.TopTeam => (65, 92),
            TeamFinancialTier.Backmarker => (30, 58),
            _ => (45, 72) // Midfield
        };

        var profile = RoleProfiles.GetValueOrDefault(role, RoleProfiles[StaffRole.ChiefEngineer]);
        var primaryCoreSet = new HashSet<CoreSkill>(profile.PrimaryCoreSkills);
        var primaryDomainSet = new HashSet<DomainSkill>(profile.PrimaryDomainSkills);

        var coreSkills = new Dictionary<CoreSkill, int>();
        foreach (var skill in Enum.GetValues<CoreSkill>())
        {
            var isPrimary = primaryCoreSet.Contains(skill);
            var min = isPrimary ? baseMin + 5 : baseMin - 10;
            var max = isPrimary ? baseMax + 5 : baseMax - 5;
            min = Math.Clamp(min, 1, 99);
            max = Math.Clamp(max, min + 1, 99);
            coreSkills[skill] = rng.Next(min, max + 1);
        }

        var domainSkills = new Dictionary<DomainSkill, int>();
        foreach (var skill in Enum.GetValues<DomainSkill>())
        {
            var isPrimary = primaryDomainSet.Contains(skill);
            var min = isPrimary ? baseMin + 5 : baseMin - 15;
            var max = isPrimary ? baseMax + 5 : baseMax - 10;
            min = Math.Clamp(min, 1, 99);
            max = Math.Clamp(max, min + 1, 99);
            domainSkills[skill] = rng.Next(min, max + 1);
        }

        return new SkillSet(coreSkills, domainSkills);
    }
}
