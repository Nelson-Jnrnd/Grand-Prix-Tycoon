using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Application.Game.Staff;

public static class StaffRoleDisplay
{
    public static string ToDisplayString(StaffRole role) => role switch
    {
        StaffRole.TeamPrincipal => "Team Principal",
        StaffRole.TechnicalDirector => "Technical Director",
        StaffRole.ChiefEngineer => "Chief Engineer",
        StaffRole.SportingDirector => "Sporting Director",
        StaffRole.TalentScout => "Talent Scout",
        _ => role.ToString()
    };

    public static StaffRole? FromDisplayString(string display) => display switch
    {
        "Team Principal" => StaffRole.TeamPrincipal,
        "Technical Director" => StaffRole.TechnicalDirector,
        "Chief Engineer" => StaffRole.ChiefEngineer,
        "Sporting Director" => StaffRole.SportingDirector,
        "Talent Scout" => StaffRole.TalentScout,
        _ => null
    };
}
