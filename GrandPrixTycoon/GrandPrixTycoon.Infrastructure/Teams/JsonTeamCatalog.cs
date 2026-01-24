using GrandPrixTycoon.Application.Teams;
using GrandPrixTycoon.Domain.Management.Teams;
using GrandPrixTycoon.Infrastructure.Teams.Json;
using System.Collections.Immutable;
using System.Text.Json;

namespace GrandPrixTycoon.Infrastructure.Teams
{
    public sealed class JsonTeamCatalog : ITeamCatalog
    {
        private readonly ITeamJsonSource _source;
        private readonly Lazy<Task<ImmutableDictionary<TeamCode, Team>>> _cache;

        public JsonTeamCatalog(ITeamJsonSource source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _cache = new Lazy<Task<ImmutableDictionary<TeamCode, Team>>>(LoadAsync);
        }

        public async Task<IReadOnlyList<Team>> GetAllAsync(CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            return dict.Values.OrderBy(t => t.Name).ToList();
        }

        public async Task<Team?> FindByCodeAsync(string code, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(code))
                return null;

            TeamCode teamCode;
            try
            {
                teamCode = new TeamCode(code);
            }
            catch (ArgumentException)
            {
                return null;
            }

            var dict = await _cache.Value.ConfigureAwait(false);
            dict.TryGetValue(teamCode, out var team);
            return team;
        }

        private async Task<ImmutableDictionary<TeamCode, Team>> LoadAsync()
        {
            await using var stream = await _source.OpenAsync().ConfigureAwait(false);

            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var items = await JsonSerializer.DeserializeAsync<List<TeamJson>>(stream, options).ConfigureAwait(false)
                        ?? new List<TeamJson>();

            var builder = ImmutableDictionary.CreateBuilder<TeamCode, Team>();

            foreach (var item in items)
            {
                if (string.IsNullOrWhiteSpace(item.Code))
                    continue;

                var code = item.Code.Trim();
                Team team;
                try
                {
                    team = new Team(
                        new TeamCode(code),
                        (item.Name ?? code).Trim(),
                        (item.FlagAsset ?? string.Empty).Trim()
                    );
                }
                catch (ArgumentException)
                {
                    continue;
                }

                builder[team.Code] = team;
            }

            return builder.ToImmutable();
        }
    }
}
