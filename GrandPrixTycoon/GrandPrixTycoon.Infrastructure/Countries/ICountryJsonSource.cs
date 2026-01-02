namespace GrandPrixTycoon.Infrastructure.Countries
{
    public interface ICountryJsonSource
    {
        Task<Stream> OpenAsync(CancellationToken ct = default);
    }
}
