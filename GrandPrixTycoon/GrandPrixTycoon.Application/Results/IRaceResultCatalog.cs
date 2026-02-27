using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Results
{
    public interface IRaceResultCatalog
    {
        Task<IReadOnlyList<RaceResult>> GetByRaceIdAsync(int raceId, CancellationToken ct = default);
        Task<IReadOnlyList<RaceResult>> GetByDriverPageIdAsync(long pageId, CancellationToken ct = default);
    }
}
