using GrandPrixTycoon.Application.Inbox;
using GrandPrixTycoon.Domain.Management.Inbox;
using GrandPrixTycoon.Infrastructure.Contracts;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Inbox;

public sealed class SqliteInboxRepository : IInboxRepository
{
    private readonly SqliteGameStateDatabase _db;

    public SqliteInboxRepository(SqliteGameStateDatabase db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<InboxMessage>> GetByTeamIdAsync(Guid gameId, int teamId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            SELECT id, team_id, title, body, severity, deep_link, created_at, is_read
            FROM inbox_items
            WHERE team_id = @teamId
            ORDER BY created_at DESC";

        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@teamId", teamId);

        var results = new List<InboxMessage>();
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
            results.Add(ReadMessage(reader));

        return results;
    }

    public async Task<int> GetUnreadCountAsync(Guid gameId, int teamId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = "SELECT COUNT(*) FROM inbox_items WHERE team_id = @teamId AND is_read = 0";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@teamId", teamId);

        var result = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        return Convert.ToInt32(result);
    }

    public async Task AddAsync(Guid gameId, InboxMessage message, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            INSERT INTO inbox_items (id, team_id, title, body, severity, deep_link, created_at, is_read)
            VALUES (@id, @teamId, @title, @body, @severity, @deepLink, @createdAt, 0)";

        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", message.Id.ToString());
        cmd.Parameters.AddWithValue("@teamId", message.TeamId);
        cmd.Parameters.AddWithValue("@title", message.Title);
        cmd.Parameters.AddWithValue("@body", message.Body);
        cmd.Parameters.AddWithValue("@severity", (int)message.Severity);
        cmd.Parameters.AddWithValue("@deepLink", (object?)message.DeepLinkSegment ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@createdAt", message.CreatedAt.ToString("O"));

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task MarkReadAsync(Guid gameId, Guid messageId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = "UPDATE inbox_items SET is_read = 1 WHERE id = @id";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", messageId.ToString());
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task MarkAllReadAsync(Guid gameId, int teamId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = "UPDATE inbox_items SET is_read = 1 WHERE team_id = @teamId";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@teamId", teamId);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private SqliteConnection OpenConnection(Guid gameId)
    {
        var cs = new SqliteConnectionStringBuilder
        {
            DataSource = _db.GetDatabasePath(gameId),
            Mode = SqliteOpenMode.ReadWrite
        }.ToString();
        return new SqliteConnection(cs);
    }

    private static InboxMessage ReadMessage(SqliteDataReader r)
    {
        var msg = new InboxMessage(
            Guid.Parse(r.GetString(0)),
            r.GetInt32(1),
            r.GetString(2),
            r.GetString(3),
            (InboxSeverity)r.GetInt32(4),
            DateTime.Parse(r.GetString(6)),
            r.IsDBNull(5) ? null : r.GetString(5));

        if (r.GetInt32(7) == 1) msg.MarkRead();
        return msg;
    }
}
