using System.Collections.Immutable;
using GrandPrixTycoon.Application.Tracks;
using GrandPrixTycoon.Domain.Racing;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Tracks
{
    public sealed class SqliteTrackCatalog : ITrackCatalog
    {
        private readonly string _databasePath;
        private readonly Lazy<Task<ImmutableDictionary<int, Track>>> _cache;

        public SqliteTrackCatalog(string databasePath)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
            _cache = new Lazy<Task<ImmutableDictionary<int, Track>>>(LoadAsync);
        }

        public async Task<IReadOnlyList<Track>> GetAllAsync(CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            return [.. dict.Values];
        }

        public async Task<Track?> FindByIdAsync(int id, CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            dict.TryGetValue(id, out var track);
            return track;
        }

        private async Task<ImmutableDictionary<int, Track>> LoadAsync()
        {
            var builder = ImmutableDictionary.CreateBuilder<int, Track>();

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync().ConfigureAwait(false);

            const string query = @"
                SELECT id, full_name, country, locality
                FROM tracks";

            await using var command = new SqliteCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                var id = reader.GetInt32(0);
                var name = reader.IsDBNull(1) ? "Unknown" : reader.GetString(1);
                var country = reader.IsDBNull(2) ? null : reader.GetString(2);
                var locality = reader.IsDBNull(3) ? null : reader.GetString(3);

                var track = new Track(id, name, country, locality);
                builder[id] = track;
            }

            return builder.ToImmutable();
        }
    }
}
