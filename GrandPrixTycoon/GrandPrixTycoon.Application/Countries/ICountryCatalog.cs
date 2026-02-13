using GrandPrixTycoon.Domain.Management.Countries;

namespace GrandPrixTycoon.Application.Countries
{
    public interface ICountryCatalog
    {
        Task<IReadOnlyList<Country>> GetAllAsync(CancellationToken ct = default);
        Task<Country?> FindByIso2Async(string iso2, CancellationToken ct = default);
        Task<Country?> FindByNameAsync(string name, CancellationToken ct = default);
    }
}
