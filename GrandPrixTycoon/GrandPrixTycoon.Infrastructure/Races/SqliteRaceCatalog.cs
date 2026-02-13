using System.Collections.Immutable;
using GrandPrixTycoon.Application.Races;
using GrandPrixTycoon.Domain.Racing;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Races
{
    public sealed class SqliteRaceCatalog : IRaceCatalog
    {
        private readonly string _databasePath;
        private readonly Lazy<Task<ImmutableDictionary<int, Race>>> _cache;

        public SqliteRaceCatalog(string databasePath)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
            _cache = new Lazy<Task<ImmutableDictionary<int, Race>>>(LoadAsync);
        }

        public async Task<IReadOnlyList<Race>> GetAllAsync(CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            return [.. dict.Values];
        }

        public async Task<Race?> FindByIdAsync(int id, CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            dict.TryGetValue(id, out var race);
            return race;
        }

        public async Task<IReadOnlyList<Race>> GetBySeasonIdAsync(int seasonId, CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            return [.. dict.Values.Where(r => r.SeasonId == seasonId).OrderBy(r => r.Order)];
        }

        private async Task<ImmutableDictionary<int, Race>> LoadAsync()
        {
            var builder = ImmutableDictionary.CreateBuilder<int, Race>();

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync().ConfigureAwait(false);

            const string query = @"
                SELECT r.id, r.season_id, r.race_name, r.race_order, r.track_id, t.full_name
                FROM races r
                LEFT JOIN tracks t ON r.track_id = t.id";

            await using var command = new SqliteCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                var id = reader.GetInt32(0);
                var seasonId = reader.GetInt32(1);
                var name = reader.IsDBNull(2) ? "Unknown" : reader.GetString(2);
                var order = reader.GetInt32(3);
                var trackId = reader.IsDBNull(4) ? (int?)null : reader.GetInt32(4);
                var trackName = reader.IsDBNull(5) ? null : reader.GetString(5);

                var race = new Race(id, seasonId, name, order, trackId, trackName);
                builder[id] = race;
            }

            return builder.ToImmutable();
        }
    }
}
