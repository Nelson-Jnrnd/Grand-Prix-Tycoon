using System;
using System.Collections.Generic;
using System.Text;

namespace GrandPrixTycoon.Infrastructure.Personnel
{
    public interface IPersonnelJsonSource
    {
        Task<Stream> OpenAsync(CancellationToken ct = default);
    }
}
