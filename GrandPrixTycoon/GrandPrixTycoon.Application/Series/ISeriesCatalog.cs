using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Series
{
    public interface ISeriesCatalog
    {
        Task<IReadOnlyList<Domain.Racing.Series>> GetAllAsync(CancellationToken ct = default);
        Task<Domain.Racing.Series?> FindByIdAsync(int id, CancellationToken ct = default);
        Task<IReadOnlyList<SeriesSummary>> GetAllSummariesAsync(CancellationToken ct = default);
    }
}
