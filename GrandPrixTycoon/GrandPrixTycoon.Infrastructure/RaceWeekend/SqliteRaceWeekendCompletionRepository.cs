using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Infrastructure.Contracts;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.RaceWeekend;

public sealed class SqliteRaceWeekendCompletionRepository : IRaceWeekendCompletionRepository
{
    private readonly SqliteGameStateDatabase _db;

    public SqliteRaceWeekendCompletionRepository(SqliteGameStateDatabase db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<RaceWeekendCompletionState?> GetAsync(Guid gameId, int round, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            SELECT round, race_id, race_name, stage, failure_stage, failure_message,
                   official_weekend_json, championship_apply_json, finance_effect_json, post_race_advance_json, updated_at
            FROM race_weekend_completions
            WHERE round = @round";

        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@round", round);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
            return null;

        return new RaceWeekendCompletionState(
            reader.GetInt32(0),
            reader.GetInt32(1),
            reader.GetString(2),
            (RaceWeekendCompletionStage)reader.GetInt32(3),
            (RaceWeekendFailureStage)reader.GetInt32(4),
            reader.IsDBNull(5) ? null : reader.GetString(5),
            reader.IsDBNull(6) ? null : reader.GetString(6),
            reader.IsDBNull(7) ? null : reader.GetString(7),
            reader.IsDBNull(8) ? null : reader.GetString(8),
            reader.IsDBNull(9) ? null : reader.GetString(9),
            reader.IsDBNull(10) ? null : DateTimeOffset.Parse(reader.GetString(10)));
    }

    public async Task UpsertAsync(Guid gameId, RaceWeekendCompletionState state, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(state);

        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            INSERT INTO race_weekend_completions
                (round, race_id, race_name, stage, failure_stage, failure_message,
                 official_weekend_json, championship_apply_json, finance_effect_json, post_race_advance_json, updated_at)
            VALUES
                (@round, @raceId, @raceName, @stage, @failureStage, @failureMessage,
                 @officialWeekendJson, @championshipApplyJson, @financeEffectJson, @postRaceAdvanceJson, @updatedAt)
            ON CONFLICT(round) DO UPDATE SET
                race_id = excluded.race_id,
                race_name = excluded.race_name,
                stage = excluded.stage,
                failure_stage = excluded.failure_stage,
                failure_message = excluded.failure_message,
                official_weekend_json = excluded.official_weekend_json,
                championship_apply_json = excluded.championship_apply_json,
                finance_effect_json = excluded.finance_effect_json,
                post_race_advance_json = excluded.post_race_advance_json,
                updated_at = excluded.updated_at";

        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@round", state.Round);
        cmd.Parameters.AddWithValue("@raceId", state.RaceId);
        cmd.Parameters.AddWithValue("@raceName", state.RaceName);
        cmd.Parameters.AddWithValue("@stage", (int)state.Stage);
        cmd.Parameters.AddWithValue("@failureStage", (int)state.FailureStage);
        cmd.Parameters.AddWithValue("@failureMessage", state.FailureMessage ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@officialWeekendJson", state.OfficialWeekendJson ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@championshipApplyJson", state.ChampionshipApplyJson ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@financeEffectJson", state.FinanceEffectJson ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@postRaceAdvanceJson", state.PostRaceAdvanceJson ?? (object)DBNull.Value);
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
