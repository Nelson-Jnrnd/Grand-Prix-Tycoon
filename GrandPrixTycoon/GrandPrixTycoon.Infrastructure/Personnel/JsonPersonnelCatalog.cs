using GrandPrixTycoon.Application.Personnel;
using GrandPrixTycoon.Domain.Management.Countries;
using GrandPrixTycoon.Domain.Management.Personnel;
using GrandPrixTycoon.Infrastructure.Personnel.Json;
using System.Collections.Immutable;
using System.Text.Json;

namespace GrandPrixTycoon.Infrastructure.Personnel
{
    public sealed class JsonPersonnelCatalog : IPersonnelCatalog
    {
        private readonly IPersonnelJsonSource _source;

        private readonly Lazy<Task<ImmutableDictionary<long, Person>>> _cache;

        public JsonPersonnelCatalog(IPersonnelJsonSource source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _cache = new Lazy<Task<ImmutableDictionary<long, Person>>>(LoadAsync);
        }
        public async Task<Person?> FindByPageIdAsync(long pageId, CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            dict.TryGetValue(pageId, out var person);
            return person;
        }

        public async Task<IReadOnlyList<Person>> GetAllAsync(CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            return [.. dict.Values];
        }

        private async Task<ImmutableDictionary<long, Person>> LoadAsync()
        {
            await using var stream = await _source.OpenAsync().ConfigureAwait(false);
            JsonSerializerOptions options = new() { PropertyNameCaseInsensitive = true };
            List<PersonJson> items = await JsonSerializer.DeserializeAsync<List<PersonJson>>(stream, options).ConfigureAwait(false)
                        ?? [];

            ImmutableDictionary<long, Person>.Builder builder = ImmutableDictionary.CreateBuilder<long, Person>();
            foreach (PersonJson item in items)
            {
                if (item.PageId <= 0)
                    throw new JsonException("PersonJson.PageId must be a positive integer.");

                // If you prefer "last wins", replace this with builder[item.PageId] = person;
                if (builder.ContainsKey(item.PageId))
                    throw new JsonException($"Duplicate PersonJson.PageId found: {item.PageId}");

                Person person = new(
                    item.PageId,
                    item.FirstName,
                    item.LastName,
                    item.DateOfBirth,
                    new Iso2(item.NationalityIso2),
                    item.Gender
                );

                builder.Add(item.PageId, person);
            }
            return builder.ToImmutable();
        }
    }
}
