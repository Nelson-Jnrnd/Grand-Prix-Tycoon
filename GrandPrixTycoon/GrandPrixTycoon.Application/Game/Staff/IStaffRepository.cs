using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Application.Game.Staff;

public interface IStaffRepository
{
    Task<StaffMember?> GetByIdAsync(Guid gameId, Guid staffId, CancellationToken ct = default);
    Task<IReadOnlyList<StaffMember>> GetByTeamIdAsync(Guid gameId, int teamId, CancellationToken ct = default);
    Task<IReadOnlyList<StaffMember>> GetUnassignedAsync(Guid gameId, CancellationToken ct = default);
    Task AddAsync(Guid gameId, int teamId, StaffMember staff, CancellationToken ct = default);
    Task UpdateTeamIdAsync(Guid gameId, Guid staffId, int newTeamId, CancellationToken ct = default);
    Task DeleteAsync(Guid gameId, Guid staffId, CancellationToken ct = default);
    Task<IReadOnlyList<StaffMember>> GetAllAsync(Guid gameId, CancellationToken ct = default);
}
