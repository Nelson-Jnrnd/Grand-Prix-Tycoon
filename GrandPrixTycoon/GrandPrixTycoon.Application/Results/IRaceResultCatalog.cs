using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Results
{
    public interface IRaceResultCatalog
    {
        Task<IReadOnlyList<RaceResult>> GetByRaceIdAsync(int raceId, CancellationToken ct = default);
        Task<IReadOnlyList<RaceResult>> GetByDriverIdAsync(Guid driverId, CancellationToken ct = default);
    }
}
