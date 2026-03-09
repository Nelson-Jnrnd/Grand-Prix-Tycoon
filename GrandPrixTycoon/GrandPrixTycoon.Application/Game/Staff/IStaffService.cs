using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Application.Game.Staff;

public interface IStaffService
{
    Task<StaffOverviewViewModel> GetStaffOverviewAsync(Guid gameId, CancellationToken ct = default);
    Task<StaffDetailViewModel?> GetStaffDetailAsync(Guid gameId, Guid staffId, CancellationToken ct = default);
    Task<IReadOnlyList<StaffCandidateVm>> GetCandidatesAsync(Guid gameId, StaffRole? roleFilter = null, CancellationToken ct = default);
    Task HireStaffAsync(Guid gameId, HireStaffRequest request, CancellationToken ct = default);
    Task ReplaceStaffAsync(Guid gameId, ReplaceStaffRequest request, CancellationToken ct = default);
}
