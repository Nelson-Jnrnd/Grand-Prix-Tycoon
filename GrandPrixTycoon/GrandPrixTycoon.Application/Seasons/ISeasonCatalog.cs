using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Seasons
{
    public interface ISeasonCatalog
    {
        Task<IReadOnlyList<Season>> GetAllAsync(CancellationToken ct = default);
        Task<Season?> FindByIdAsync(int id, CancellationToken ct = default);
        Task<IReadOnlyList<Season>> GetBySeriesIdAsync(int seriesId, CancellationToken ct = default);
    }
}
