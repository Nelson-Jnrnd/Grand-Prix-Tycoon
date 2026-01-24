using GrandPrixTycoon.Domain.Management.Teams;

namespace GrandPrixTycoon.Application.Teams
{
    public interface ITeamCatalog
    {
        Task<IReadOnlyList<Team>> GetAllAsync(CancellationToken ct = default);
        Task<Team?> FindByCodeAsync(string code, CancellationToken ct = default);
    }
}
