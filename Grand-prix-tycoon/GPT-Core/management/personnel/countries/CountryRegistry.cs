using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GPT_Core.management.personnel.countries
{
    public sealed class CountryRegistry
    {
        private readonly Dictionary<string, Country> _byIso2 = new(StringComparer.OrdinalIgnoreCase);
        private bool _isLoaded;

        public bool IsLoaded => _isLoaded;

        public IReadOnlyCollection<Country> GetAll()
        {
            EnsureLoaded();
            return _byIso2.Values.OrderBy(c => c.Name).ToList().AsReadOnly();
        }

        public Country GetByIso2(string iso2)
        {
            EnsureLoaded();

            if (string.IsNullOrWhiteSpace(iso2))
                throw new ArgumentException("ISO2 must be provided.", nameof(iso2));

            if (_byIso2.TryGetValue(iso2.Trim(), out var country))
                return country;

            throw new KeyNotFoundException($"Country with ISO2 '{iso2}' was not found.");
        }

        public bool TryGetByIso2(string iso2, out Country? country)
        {
            country = null;

            if (!_isLoaded || string.IsNullOrWhiteSpace(iso2))
                return false;

            return _byIso2.TryGetValue(iso2.Trim(), out country);
        }

        /// <summary>
        /// Loads from an embedded resource JSON (recommended for GPT_Core or a shared assembly).
        /// Example resource name: "Your.Assembly.Namespace.Data.countries.json"
        /// </summary>
        public async Task LoadFromEmbeddedResourceAsync(
            Assembly assembly,
            string resourceName,
            CancellationToken ct = default)
        {
            if (assembly is null) throw new ArgumentNullException(nameof(assembly));
            if (string.IsNullOrWhiteSpace(resourceName)) throw new ArgumentException("Resource name must be provided.", nameof(resourceName));

            await using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is null)
            {
                var available = string.Join(Environment.NewLine, assembly.GetManifestResourceNames());
                throw new FileNotFoundException(
                    $"Embedded resource '{resourceName}' not found in assembly '{assembly.FullName}'. Available resources:{Environment.NewLine}{available}");
            }

            await LoadFromJsonStreamAsync(stream, ct).ConfigureAwait(false);
        }

        /// <summary>
        /// Loads from a JSON stream (useful for tests or custom storage).
        /// </summary>
        public async Task LoadFromJsonStreamAsync(Stream jsonStream, CancellationToken ct = default)
        {
            if (jsonStream is null) throw new ArgumentNullException(nameof(jsonStream));

            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            var items = await JsonSerializer.DeserializeAsync<List<CountryJson>>(jsonStream, options, ct).ConfigureAwait(false)
                        ?? new List<CountryJson>();

            _byIso2.Clear();

            foreach (var item in items)
            {
                var iso2 = (item.Iso2 ?? string.Empty).Trim();
                if (iso2.Length != 2)
                    continue;

                var country = new Country(
                    Iso2: iso2.ToUpperInvariant(),
                    Name: (item.Name ?? iso2).Trim(),
                    Region: ParseRegion(item.Region),
                    FlagAsset: (item.FlagAsset ?? string.Empty).Trim()
                );

                _byIso2[country.Iso2] = country;
            }

            _isLoaded = true;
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

        private void EnsureLoaded()
        {
            if (!_isLoaded)
                throw new InvalidOperationException("CountryRegistry is not loaded. Call LoadFromJsonAsync(...) first.");
        }
    }
}
