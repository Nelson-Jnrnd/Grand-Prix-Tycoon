using GrandPrixTycoon.Application.Countries;
using GrandPrixTycoon.Domain.Management.Countries;
using GrandPrixTycoon.Infrastructure.Countries.Json;
using System.Collections.Immutable;
using System.Text.Json;

namespace GrandPrixTycoon.Infrastructure.Countries
{
 
    public sealed class JsonCountryCatalog : ICountryCatalog
    {
        private readonly ICountryJsonSource _source;

        private readonly Lazy<Task<(ImmutableDictionary<Iso2, Country> ByIso2, ImmutableDictionary<string, Country> ByName)>> _cache;

        public JsonCountryCatalog(ICountryJsonSource source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _cache = new Lazy<Task<(ImmutableDictionary<Iso2, Country>, ImmutableDictionary<string, Country>)>>(LoadAsync);
        }

        public async Task<IReadOnlyList<Country>> GetAllAsync(CancellationToken ct = default)
        {
            var (byIso2, _) = await _cache.Value.ConfigureAwait(false);
            return byIso2.Values.OrderBy(c => c.Name).ToList();
        }

        public async Task<Country?> FindByIso2Async(string iso2, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(iso2))
                return null;

            Iso2 iso2Key = new Iso2(iso2);
            var (byIso2, _) = await _cache.Value.ConfigureAwait(false);
            byIso2.TryGetValue(iso2Key, out var country);
            return country;
        }

        public async Task<Country?> FindByNameAsync(string name, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            var (_, byName) = await _cache.Value.ConfigureAwait(false);
            byName.TryGetValue(NormalizeName(name), out var country);
            return country;
        }

        private static string NormalizeName(string name) =>
            name.Trim().ToUpperInvariant();

        private async Task<(ImmutableDictionary<Iso2, Country>, ImmutableDictionary<string, Country>)> LoadAsync()
        {
            await using var stream = await _source.OpenAsync().ConfigureAwait(false);

            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var items = await JsonSerializer.DeserializeAsync<List<CountryJson>>(stream, options).ConfigureAwait(false)
                        ?? new List<CountryJson>();

            var byIso2Builder = ImmutableDictionary.CreateBuilder<Iso2, Country>();
            var byNameBuilder = ImmutableDictionary.CreateBuilder<string, Country>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in items)
            {
                if (string.IsNullOrWhiteSpace(item.Iso2))
                    continue;

                var iso2 = item.Iso2.Trim();
                if (iso2.Length != 2)
                    continue;

                var countryName = (item.Name ?? iso2).Trim();
                var country = new Country(
                    new Iso2(iso2),
                    countryName,
                    ParseRegion(item.Region),
                    (item.FlagAsset ?? string.Empty).Trim()
                );

                byIso2Builder[country.Iso2] = country;
                byNameBuilder[NormalizeName(countryName)] = country;
            }

            return (byIso2Builder.ToImmutable(), byNameBuilder.ToImmutable());
        }

        private static TalentRegion ParseRegion(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return TalentRegion.Unknown;

            return value.Trim() switch
            {
                "Europe" => TalentRegion.Europe,
                "North America" => TalentRegion.NorthAmerica,
                "South America" => TalentRegion.SouthAmerica,
                "Middle East" => TalentRegion.MiddleEast,
                "Africa" => TalentRegion.Africa,
                "Asia" => TalentRegion.Asia,
                "Oceania" => TalentRegion.Oceania,
                _ => TalentRegion.Unknown
            };
        }
    }
}
