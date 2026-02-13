using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Races
{
    public interface IRaceCatalog
    {
        Task<IReadOnlyList<Race>> GetAllAsync(CancellationToken ct = default);
        Task<Race?> FindByIdAsync(int id, CancellationToken ct = default);
        Task<IReadOnlyList<Race>> GetBySeasonIdAsync(int seasonId, CancellationToken ct = default);
    }
}
