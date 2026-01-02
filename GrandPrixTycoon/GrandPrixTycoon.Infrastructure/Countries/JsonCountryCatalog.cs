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

        private readonly Lazy<Task<ImmutableDictionary<string, Country>>> _cache;

        public JsonCountryCatalog(ICountryJsonSource source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _cache = new Lazy<Task<ImmutableDictionary<string, Country>>>(LoadAsync);
        }

        public async Task<IReadOnlyList<Country>> GetAllAsync(CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            return dict.Values.OrderBy(c => c.Name).ToList();
        }

        public async Task<Country?> FindByIso2Async(string iso2, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(iso2))
                return null;

            var dict = await _cache.Value.ConfigureAwait(false);
            dict.TryGetValue(iso2.Trim().ToUpperInvariant(), out var country);
            return country;
        }

        private async Task<ImmutableDictionary<string, Country>> LoadAsync()
        {
            await using var stream = await _source.OpenAsync().ConfigureAwait(false);

            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var items = await JsonSerializer.DeserializeAsync<List<CountryJson>>(stream, options).ConfigureAwait(false)
                        ?? new List<CountryJson>();

            var builder = ImmutableDictionary.CreateBuilder<string, Country>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in items)
            {
                if (string.IsNullOrWhiteSpace(item.Iso2))
                    continue;

                var iso2 = item.Iso2.Trim();
                if (iso2.Length != 2)
                    continue;

                var country = new Country(
                    iso2,
                    (item.Name ?? iso2).Trim(),
                    ParseRegion(item.Region),
                    (item.FlagAsset ?? string.Empty).Trim()
                );

                builder[country.Iso2] = country;
            }

            return builder.ToImmutable();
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
