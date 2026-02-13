using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Entries
{
    public interface ISeasonEntryCatalog
    {
        Task<IReadOnlyList<SeasonEntry>> GetBySeasonIdAsync(int seasonId, CancellationToken ct = default);
        Task<SeasonEntry?> FindByIdAsync(int id, CancellationToken ct = default);
    }
}
