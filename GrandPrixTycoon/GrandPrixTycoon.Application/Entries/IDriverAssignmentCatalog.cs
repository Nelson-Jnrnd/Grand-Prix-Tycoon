using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Entries
{
    public interface IDriverAssignmentCatalog
    {
        Task<IReadOnlyList<DriverAssignment>> GetByEntryIdAsync(int entryId, CancellationToken ct = default);
        Task<IReadOnlyList<DriverAssignment>> GetByDriverIdAsync(Guid driverId, CancellationToken ct = default);
    }
}
