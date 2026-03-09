namespace GrandPrixTycoon.Domain.Management.Personnel;

public sealed record TeamStaffStructure(
    string SeriesSlug,
    IReadOnlyList<StaffRole> RequiredRoles,
    IReadOnlyList<StaffRole> OptionalRoles);
