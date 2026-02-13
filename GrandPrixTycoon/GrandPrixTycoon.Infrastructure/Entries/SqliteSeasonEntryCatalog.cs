using System.Collections.Immutable;
using GrandPrixTycoon.Application.Entries;
using GrandPrixTycoon.Domain.Racing;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Entries
{
    public sealed class SqliteSeasonEntryCatalog : ISeasonEntryCatalog
    {
        private readonly string _databasePath;
        private readonly Lazy<Task<ImmutableDictionary<int, SeasonEntry>>> _cache;

        public SqliteSeasonEntryCatalog(string databasePath)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
            _cache = new Lazy<Task<ImmutableDictionary<int, SeasonEntry>>>(LoadAsync);
        }

        public async Task<IReadOnlyList<SeasonEntry>> GetBySeasonIdAsync(int seasonId, CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            return [.. dict.Values.Where(e => e.SeasonId == seasonId)];
        }

        public async Task<SeasonEntry?> FindByIdAsync(int id, CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            dict.TryGetValue(id, out var entry);
            return entry;
        }

        private async Task<ImmutableDictionary<int, SeasonEntry>> LoadAsync()
        {
            var builder = ImmutableDictionary.CreateBuilder<int, SeasonEntry>();

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync().ConfigureAwait(false);

            const string query = @"
                SELECT id, season_id, car_number, team_id, team_name
                FROM entries";

            await using var command = new SqliteCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                var id = reader.GetInt32(0);
                var seasonId = reader.GetInt32(1);
                var carNumber = reader.IsDBNull(2) ? null : reader.GetString(2);
                var teamId = reader.IsDBNull(3) ? (int?)null : reader.GetInt32(3);
                var teamName = reader.IsDBNull(4) ? null : reader.GetString(4);

                var entry = new SeasonEntry(id, seasonId, carNumber, teamId, teamName);
                builder[id] = entry;
            }

            return builder.ToImmutable();
        }
    }
}
