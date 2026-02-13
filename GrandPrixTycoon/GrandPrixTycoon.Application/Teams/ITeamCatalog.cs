using GrandPrixTycoon.Domain.Management.Teams;

namespace GrandPrixTycoon.Application.Teams
{
    public interface ITeamCatalog
    {
        Task<IReadOnlyList<Team>> GetAllAsync(CancellationToken ct = default);
        Task<Team?> FindByIdAsync(int id, CancellationToken ct = default);
        Task<Team?> FindByNameAsync(string name, CancellationToken ct = default);
    }
}
