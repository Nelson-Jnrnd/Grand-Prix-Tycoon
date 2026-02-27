using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Application.Drivers
{
    public interface IDriverCatalog
    {
        Task<IReadOnlyList<Driver>> GetAllAsync(CancellationToken ct = default);
        Task<Driver?> FindByPageIdAsync(long pageId, CancellationToken ct = default);
    }
}
