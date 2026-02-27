using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Entries
{
    public interface IDriverAssignmentCatalog
    {
        Task<IReadOnlyList<DriverAssignment>> GetByEntryIdAsync(int entryId, CancellationToken ct = default);
        Task<IReadOnlyList<DriverAssignment>> GetByDriverPageIdAsync(long pageId, CancellationToken ct = default);
    }
}
