using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Tracks
{
    public interface ITrackCatalog
    {
        Task<IReadOnlyList<Track>> GetAllAsync(CancellationToken ct = default);
        Task<Track?> FindByIdAsync(int id, CancellationToken ct = default);
    }
}
