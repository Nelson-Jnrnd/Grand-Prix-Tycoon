using GrandPrixTycoon.Domain.Management.Personnel;
using System;
using System.Collections.Generic;
using System.Text;

namespace GrandPrixTycoon.Application.Personnel
{
    public interface IPersonnelCatalog
    {
        Task<IReadOnlyList<Person>> GetAllAsync(CancellationToken ct = default);
        Task<Person?> FindByPageIdAsync(long pageId, CancellationToken ct = default);
    }
}
