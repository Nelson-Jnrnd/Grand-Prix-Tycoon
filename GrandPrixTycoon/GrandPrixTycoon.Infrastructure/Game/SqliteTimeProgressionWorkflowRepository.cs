using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Infrastructure.Contracts;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Game;

public sealed class SqliteTimeProgressionWorkflowRepository : ITimeProgressionWorkflowRepository
{
    private readonly SqliteGameStateDatabase _db;

    public SqliteTimeProgressionWorkflowRepository(SqliteGameStateDatabase db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<TimeProgressionWorkflowState?> GetAsync(Guid gameId, string workflowKey, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowKey);

        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            SELECT workflow_key, workflow_type, previous_date, target_date, target_checkpoint_type,
                   target_display_name, round, race_id, status, stage, failure_disposition,
                   failure_message, processed_checkpoint_count, completed_result_json, updated_at
            FROM time_progression_workflows
            WHERE workflow_key = @workflowKey";

        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@workflowKey", workflowKey);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
            return null;

        return new TimeProgressionWorkflowState(
            reader.GetString(0),
            reader.GetString(1),
            DateOnly.Parse(reader.GetString(2)),
            DateOnly.Parse(reader.GetString(3)),
            reader.GetString(4),
            reader.GetString(5),
            reader.IsDBNull(6) ? null : reader.GetInt32(6),
            reader.IsDBNull(7) ? null : reader.GetInt32(7),
            (TimeProgressionWorkflowStatus)reader.GetInt32(8),
            (TimeProgressionWorkflowStage)reader.GetInt32(9),
            (TimeProgressionWorkflowFailureDisposition)reader.GetInt32(10),
            reader.IsDBNull(11) ? null : reader.GetString(11),
            reader.GetInt32(12),
            reader.IsDBNull(13) ? null : reader.GetString(13),
            reader.IsDBNull(14) ? null : DateTimeOffset.Parse(reader.GetString(14)));
    }

    public async Task UpsertAsync(Guid gameId, TimeProgressionWorkflowState state, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(state);

        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            INSERT INTO time_progression_workflows
                (workflow_key, workflow_type, previous_date, target_date, target_checkpoint_type,
                 target_display_name, round, race_id, status, stage, failure_disposition,
                 failure_message, processed_checkpoint_count, completed_result_json, updated_at)
            VALUES
                (@workflowKey, @workflowType, @previousDate, @targetDate, @targetCheckpointType,
                 @targetDisplayName, @round, @raceId, @status, @stage, @failureDisposition,
                 @failureMessage, @processedCheckpointCount, @completedResultJson, @updatedAt)
            ON CONFLICT(workflow_key) DO UPDATE SET
                workflow_type = excluded.workflow_type,
                previous_date = excluded.previous_date,
                target_date = excluded.target_date,
                target_checkpoint_type = excluded.target_checkpoint_type,
                target_display_name = excluded.target_display_name,
                round = excluded.round,
                race_id = excluded.race_id,
                status = excluded.status,
                stage = excluded.stage,
                failure_disposition = excluded.failure_disposition,
                failure_message = excluded.failure_message,
                processed_checkpoint_count = excluded.processed_checkpoint_count,
                completed_result_json = excluded.completed_result_json,
                updated_at = excluded.updated_at";

        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@workflowKey", state.WorkflowKey);
        cmd.Parameters.AddWithValue("@workflowType", state.WorkflowType);
        cmd.Parameters.AddWithValue("@previousDate", state.PreviousDate.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("@targetDate", state.TargetDate.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("@targetCheckpointType", state.TargetCheckpointType);
        cmd.Parameters.AddWithValue("@targetDisplayName", state.TargetDisplayName);
        cmd.Parameters.AddWithValue("@round", state.Round ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@raceId", state.RaceId ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@status", (int)state.Status);
        cmd.Parameters.AddWithValue("@stage", (int)state.Stage);
        cmd.Parameters.AddWithValue("@failureDisposition", (int)state.FailureDisposition);
        cmd.Parameters.AddWithValue("@failureMessage", state.FailureMessage ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@processedCheckpointCount", state.ProcessedCheckpointCount);
        cmd.Parameters.AddWithValue("@completedResultJson", state.CompletedResultJson ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@updatedAt", state.UpdatedAt?.ToString("o") ?? DateTimeOffset.UtcNow.ToString("o"));
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private SqliteConnection OpenConnection(Guid gameId)
    {
        var cs = new SqliteConnectionStringBuilder
        {
            DataSource = _db.GetDatabasePath(gameId),
            Mode = SqliteOpenMode.ReadWrite,
            ForeignKeys = true
        }.ToString();

        return new SqliteConnection(cs);
    }
}
