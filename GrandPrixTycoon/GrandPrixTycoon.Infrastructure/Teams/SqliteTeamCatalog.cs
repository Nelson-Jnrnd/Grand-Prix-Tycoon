using System.Collections.Immutable;
using GrandPrixTycoon.Application.Teams;
using GrandPrixTycoon.Domain.Management.Teams;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Teams
{
    public sealed class SqliteTeamCatalog : ITeamCatalog
    {
        private readonly string _databasePath;
        private readonly Lazy<Task<(ImmutableDictionary<int, Team> ById, ImmutableDictionary<string, Team> ByName)>> _cache;

        public SqliteTeamCatalog(string databasePath)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
            _cache = new Lazy<Task<(ImmutableDictionary<int, Team>, ImmutableDictionary<string, Team>)>>(LoadAsync);
        }

        public async Task<IReadOnlyList<Team>> GetAllAsync(CancellationToken ct = default)
        {
            var (byId, _) = await _cache.Value.ConfigureAwait(false);
            return [.. byId.Values];
        }

        public async Task<Team?> FindByIdAsync(int id, CancellationToken ct = default)
        {
            var (byId, _) = await _cache.Value.ConfigureAwait(false);
            byId.TryGetValue(id, out var team);
            return team;
        }

        public async Task<Team?> FindByNameAsync(string name, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            var (_, byName) = await _cache.Value.ConfigureAwait(false);
            byName.TryGetValue(NormalizeName(name), out var team);
            return team;
        }

        private static string NormalizeName(string name) =>
            name.Trim().ToUpperInvariant();

        private async Task<(ImmutableDictionary<int, Team>, ImmutableDictionary<string, Team>)> LoadAsync()
        {
            var byIdBuilder = ImmutableDictionary.CreateBuilder<int, Team>();
            var byNameBuilder = ImmutableDictionary.CreateBuilder<string, Team>(StringComparer.OrdinalIgnoreCase);

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync().ConfigureAwait(false);

            const string query = @"
                SELECT id, name, country, [base]
                FROM teams";

            await using var command = new SqliteCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                var id = reader.GetInt32(0);
                var name = reader.IsDBNull(1) ? "Unknown" : reader.GetString(1);
                var country = reader.IsDBNull(2) ? null : reader.GetString(2);
                var baseLocation = reader.IsDBNull(3) ? null : reader.GetString(3);

                var team = new Team(id, name, country, baseLocation);
                byIdBuilder[id] = team;
                byNameBuilder[NormalizeName(name)] = team;
            }

            return (byIdBuilder.ToImmutable(), byNameBuilder.ToImmutable());
        }
    }
}
