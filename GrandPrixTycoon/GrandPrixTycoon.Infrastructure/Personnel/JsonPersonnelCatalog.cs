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

        private readonly Lazy<Task<ImmutableDictionary<Guid, Person>>> _cache;

        public JsonPersonnelCatalog(IPersonnelJsonSource source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _cache = new Lazy<Task<ImmutableDictionary<Guid, Person>>>(LoadAsync);
        }
        public async Task<Person?> FindByIdAsync(Guid id, CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            dict.TryGetValue(id, out var person);
            return person;
        }

        public async Task<IReadOnlyList<Person>> GetAllAsync(CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            return [.. dict.Values];
        }

        private async Task<ImmutableDictionary<Guid, Person>> LoadAsync()
        {
            await using var stream = await _source.OpenAsync().ConfigureAwait(false);
            JsonSerializerOptions options = new() { PropertyNameCaseInsensitive = true };
            List<PersonJson> items = await JsonSerializer.DeserializeAsync<List<PersonJson>>(stream, options).ConfigureAwait(false)
                        ?? [];

            ImmutableDictionary<Guid, Person>.Builder builder = ImmutableDictionary.CreateBuilder<Guid, Person>();
            foreach (PersonJson item in items)
            {
                if (item.Id == Guid.Empty)
                    throw new JsonException("PersonJson.Id must not be empty.");

                // If you prefer "last wins", replace this with builder[item.Id] = person;
                if (builder.ContainsKey(item.Id))
                    throw new JsonException($"Duplicate PersonJson.Id found: {item.Id}");

                Person person = new(
                    item.Id,
                    item.FirstName,
                    item.LastName,
                    item.DateOfBirth,
                    new Iso2(item.NationalityIso2),
                    item.Gender
                );

                builder.Add(item.Id, person);
            }
            return builder.ToImmutable();
        }
    }
}
