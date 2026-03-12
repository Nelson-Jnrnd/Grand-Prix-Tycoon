using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Infrastructure.Contracts;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Championship;

public sealed class SqliteChampionshipRepository : IChampionshipRepository
{
    private readonly SqliteGameStateDatabase _db;

    public SqliteChampionshipRepository(SqliteGameStateDatabase db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<ChampionshipPersistenceState> LoadAsync(Guid gameId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        var state = await LoadSeasonStateAsync(connection, ct).ConfigureAwait(false);
        var rounds = await LoadRoundsAsync(connection, ct).ConfigureAwait(false);
        var driverResults = await LoadDriverResultsAsync(connection, ct).ConfigureAwait(false);
        var teamResults = await LoadTeamResultsAsync(connection, ct).ConfigureAwait(false);

        return new ChampionshipPersistenceState(state, rounds, driverResults, teamResults);
    }

    public async Task<bool> TryMigrateLegacyAsync(
        Guid gameId,
        ChampionshipSeasonState initialState,
        CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        var roundCount = await ExecuteScalarIntAsync(
            connection,
            "SELECT COUNT(1) FROM championship_official_rounds",
            ct).ConfigureAwait(false);

        if (roundCount > 0)
            return false;

        var legacyRoundCount = await ExecuteScalarIntAsync(
            connection,
            "SELECT COUNT(1) FROM championship_completed_races",
            ct).ConfigureAwait(false);

        if (legacyRoundCount == 0)
            return false;

        using var tx = connection.BeginTransaction();

        const string readRoundsSql = @"
            SELECT round, race_id, race_name, completed_at
            FROM championship_completed_races
            ORDER BY round";
        var rounds = new List<(int Round, int RaceId, string RaceName, DateTimeOffset AppliedAt)>();
        await using (var cmd = new SqliteCommand(readRoundsSql, connection, tx))
        await using (var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                rounds.Add((
                    reader.GetInt32(0),
                    reader.GetInt32(1),
                    reader.GetString(2),
                    DateTimeOffset.Parse(reader.GetString(3))));
            }
        }

        const string readDriverSql = @"
            SELECT round, driver_page_id, driver_name, team_id, team_name, finish_position, points_awarded, is_classified
            FROM championship_driver_results
            ORDER BY round, finish_position";

        var legacyResults = new List<OfficialDriverResult>();
        await using (var cmd = new SqliteCommand(readDriverSql, connection, tx))
        await using (var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                legacyResults.Add(new OfficialDriverResult(
                    reader.GetInt32(0),
                    reader.IsDBNull(1) ? null : reader.GetInt64(1),
                    reader.GetString(2),
                    reader.IsDBNull(3) ? null : reader.GetInt32(3),
                    reader.GetString(4),
                    reader.GetInt32(5),
                    (decimal)reader.GetDouble(6),
                    reader.GetInt32(7) != 0));
            }
        }

        foreach (var round in rounds)
        {
            await InsertRoundAsync(connection, tx, new OfficialRoundRecord(
                initialState.SeasonId,
                round.Round,
                round.RaceId,
                round.RaceName,
                OfficialRoundResultStatus.Official,
                1,
                "LegacyMigration",
                round.AppliedAt), ct).ConfigureAwait(false);
        }

        foreach (var driver in legacyResults)
        {
            await InsertDriverResultAsync(connection, tx, driver, ct).ConfigureAwait(false);
        }

        foreach (var team in BuildTeamResults(legacyResults))
        {
            await InsertTeamResultAsync(connection, tx, team, ct).ConfigureAwait(false);
        }

        var completedRounds = rounds.Count;
        var lastRound = rounds.LastOrDefault();
        var status = completedRounds == 0
            ? ChampionshipSeasonStatus.NotStarted
            : completedRounds >= initialState.TotalRounds
                ? ChampionshipSeasonStatus.Completed
                : ChampionshipSeasonStatus.InProgress;

        await UpsertSeasonStateAsync(
            connection,
            tx,
            initialState with
            {
                CurrentRound = lastRound.Round,
                CompletedRounds = completedRounds,
                Status = status,
                LastAppliedRound = lastRound.Round == 0 ? null : lastRound.Round,
                LastRaceId = lastRound.RaceId == 0 ? null : lastRound.RaceId,
                LastRaceName = lastRound.RaceName,
                LastAppliedAt = lastRound.AppliedAt
            },
            ct).ConfigureAwait(false);

        tx.Commit();
        return true;
    }

    public async Task UpsertSeasonStateAsync(
        Guid gameId,
        ChampionshipSeasonState state,
        CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);
        using var tx = connection.BeginTransaction();
        await UpsertSeasonStateAsync(connection, tx, state, ct).ConfigureAwait(false);
        tx.Commit();
    }

    public async Task ApplyOfficialRoundAsync(
        Guid gameId,
        ChampionshipSeasonState state,
        OfficialRoundRecord round,
        IReadOnlyList<OfficialDriverResult> driverResults,
        IReadOnlyList<OfficialTeamResult> teamResults,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(round);
        ArgumentNullException.ThrowIfNull(driverResults);
        ArgumentNullException.ThrowIfNull(teamResults);

        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);
        using var tx = connection.BeginTransaction();

        await InsertRoundAsync(connection, tx, round, ct).ConfigureAwait(false);

        foreach (var driver in driverResults)
            await InsertDriverResultAsync(connection, tx, driver, ct).ConfigureAwait(false);

        foreach (var team in teamResults)
            await InsertTeamResultAsync(connection, tx, team, ct).ConfigureAwait(false);

        await UpsertSeasonStateAsync(connection, tx, state, ct).ConfigureAwait(false);

        tx.Commit();
    }

    private static async Task<ChampionshipSeasonState?> LoadSeasonStateAsync(SqliteConnection connection, CancellationToken ct)
    {
        const string sql = @"
            SELECT season_id, total_rounds, current_round, completed_rounds, status, finalized_at,
                   last_applied_round, last_race_id, last_race_name, last_applied_at
            FROM championship_season_state
            LIMIT 1";

        await using var cmd = new SqliteCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
            return null;

        return new ChampionshipSeasonState(
            reader.GetInt32(0),
            reader.GetInt32(1),
            reader.GetInt32(2),
            reader.GetInt32(3),
            (ChampionshipSeasonStatus)reader.GetInt32(4),
            reader.IsDBNull(5) ? null : DateTimeOffset.Parse(reader.GetString(5)),
            reader.IsDBNull(6) ? null : reader.GetInt32(6),
            reader.IsDBNull(7) ? null : reader.GetInt32(7),
            reader.IsDBNull(8) ? null : reader.GetString(8),
            reader.IsDBNull(9) ? null : DateTimeOffset.Parse(reader.GetString(9)));
    }

    private static async Task<IReadOnlyList<OfficialRoundRecord>> LoadRoundsAsync(SqliteConnection connection, CancellationToken ct)
    {
        const string sql = @"
            SELECT season_id, round, race_id, race_name, result_status, result_version, source, applied_at
            FROM championship_official_rounds
            ORDER BY round";

        await using var cmd = new SqliteCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);

        var results = new List<OfficialRoundRecord>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(new OfficialRoundRecord(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetInt32(2),
                reader.GetString(3),
                (OfficialRoundResultStatus)reader.GetInt32(4),
                reader.GetInt32(5),
                reader.GetString(6),
                DateTimeOffset.Parse(reader.GetString(7))));
        }

        return results;
    }

    private static async Task<IReadOnlyList<OfficialDriverResult>> LoadDriverResultsAsync(SqliteConnection connection, CancellationToken ct)
    {
        const string sql = @"
            SELECT round, driver_page_id, driver_name, team_id, team_name, finish_position, points_awarded, is_classified
            FROM championship_official_driver_results
            ORDER BY round, finish_position";

        await using var cmd = new SqliteCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);

        var results = new List<OfficialDriverResult>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(new OfficialDriverResult(
                reader.GetInt32(0),
                reader.IsDBNull(1) ? null : reader.GetInt64(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetInt32(3),
                reader.GetString(4),
                reader.GetInt32(5),
                (decimal)reader.GetDouble(6),
                reader.GetInt32(7) != 0));
        }

        return results;
    }

    private static async Task<IReadOnlyList<OfficialTeamResult>> LoadTeamResultsAsync(SqliteConnection connection, CancellationToken ct)
    {
        const string sql = @"
            SELECT round, team_id, team_name, championship_position, points_awarded
            FROM championship_official_team_results
            ORDER BY round, championship_position";

        await using var cmd = new SqliteCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);

        var results = new List<OfficialTeamResult>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(new OfficialTeamResult(
                reader.GetInt32(0),
                reader.IsDBNull(1) ? null : reader.GetInt32(1),
                reader.GetString(2),
                reader.GetInt32(3),
                (decimal)reader.GetDouble(4)));
        }

        return results;
    }

    private static async Task InsertRoundAsync(
        SqliteConnection connection,
        SqliteTransaction tx,
        OfficialRoundRecord round,
        CancellationToken ct)
    {
        const string sql = @"
            INSERT INTO championship_official_rounds
                (season_id, round, race_id, race_name, result_status, result_version, source, applied_at)
            VALUES
                (@seasonId, @round, @raceId, @raceName, @status, @version, @source, @appliedAt)";

        await using var cmd = new SqliteCommand(sql, connection, tx);
        cmd.Parameters.AddWithValue("@seasonId", round.SeasonId);
        cmd.Parameters.AddWithValue("@round", round.Round);
        cmd.Parameters.AddWithValue("@raceId", round.RaceId);
        cmd.Parameters.AddWithValue("@raceName", round.RaceName);
        cmd.Parameters.AddWithValue("@status", (int)round.Status);
        cmd.Parameters.AddWithValue("@version", round.ResultVersion);
        cmd.Parameters.AddWithValue("@source", round.Source);
        cmd.Parameters.AddWithValue("@appliedAt", round.AppliedAt.ToString("o"));
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static async Task InsertDriverResultAsync(
        SqliteConnection connection,
        SqliteTransaction tx,
        OfficialDriverResult result,
        CancellationToken ct)
    {
        const string sql = @"
            INSERT INTO championship_official_driver_results
                (round, driver_page_id, driver_name, team_id, team_name, finish_position, points_awarded, is_classified)
            VALUES
                (@round, @driverPageId, @driverName, @teamId, @teamName, @finishPosition, @pointsAwarded, @isClassified)";

        await using var cmd = new SqliteCommand(sql, connection, tx);
        cmd.Parameters.AddWithValue("@round", result.Round);
        cmd.Parameters.AddWithValue("@driverPageId", result.DriverPageId.HasValue ? result.DriverPageId.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("@driverName", result.DriverName);
        cmd.Parameters.AddWithValue("@teamId", result.TeamId.HasValue ? result.TeamId.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("@teamName", result.TeamName);
        cmd.Parameters.AddWithValue("@finishPosition", result.FinishPosition);
        cmd.Parameters.AddWithValue("@pointsAwarded", (double)result.PointsAwarded);
        cmd.Parameters.AddWithValue("@isClassified", result.IsClassified ? 1 : 0);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static async Task InsertTeamResultAsync(
        SqliteConnection connection,
        SqliteTransaction tx,
        OfficialTeamResult result,
        CancellationToken ct)
    {
        const string sql = @"
            INSERT INTO championship_official_team_results
                (round, team_id, team_name, championship_position, points_awarded)
            VALUES
                (@round, @teamId, @teamName, @championshipPosition, @pointsAwarded)";

        await using var cmd = new SqliteCommand(sql, connection, tx);
        cmd.Parameters.AddWithValue("@round", result.Round);
        cmd.Parameters.AddWithValue("@teamId", result.TeamId.HasValue ? result.TeamId.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("@teamName", result.TeamName);
        cmd.Parameters.AddWithValue("@championshipPosition", result.ChampionshipPosition);
        cmd.Parameters.AddWithValue("@pointsAwarded", (double)result.PointsAwarded);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static async Task UpsertSeasonStateAsync(
        SqliteConnection connection,
        SqliteTransaction tx,
        ChampionshipSeasonState state,
        CancellationToken ct)
    {
        const string sql = @"
            INSERT INTO championship_season_state
                (season_id, total_rounds, current_round, completed_rounds, status, finalized_at,
                 last_applied_round, last_race_id, last_race_name, last_applied_at)
            VALUES
                (@seasonId, @totalRounds, @currentRound, @completedRounds, @status, @finalizedAt,
                 @lastAppliedRound, @lastRaceId, @lastRaceName, @lastAppliedAt)
            ON CONFLICT(season_id) DO UPDATE SET
                total_rounds = excluded.total_rounds,
                current_round = excluded.current_round,
                completed_rounds = excluded.completed_rounds,
                status = excluded.status,
                finalized_at = excluded.finalized_at,
                last_applied_round = excluded.last_applied_round,
                last_race_id = excluded.last_race_id,
                last_race_name = excluded.last_race_name,
                last_applied_at = excluded.last_applied_at";

        await using var cmd = new SqliteCommand(sql, connection, tx);
        cmd.Parameters.AddWithValue("@seasonId", state.SeasonId);
        cmd.Parameters.AddWithValue("@totalRounds", state.TotalRounds);
        cmd.Parameters.AddWithValue("@currentRound", state.CurrentRound);
        cmd.Parameters.AddWithValue("@completedRounds", state.CompletedRounds);
        cmd.Parameters.AddWithValue("@status", (int)state.Status);
        cmd.Parameters.AddWithValue("@finalizedAt", state.FinalizedAt?.ToString("o") ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@lastAppliedRound", state.LastAppliedRound ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@lastRaceId", state.LastRaceId ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@lastRaceName", state.LastRaceName ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@lastAppliedAt", state.LastAppliedAt?.ToString("o") ?? (object)DBNull.Value);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static IReadOnlyList<OfficialTeamResult> BuildTeamResults(IReadOnlyList<OfficialDriverResult> driverResults)
    {
        return driverResults
            .GroupBy(
                r => r.TeamId.HasValue ? $"tid:{r.TeamId.Value}" : $"name:{r.TeamName}",
                StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var first = g.First();
                return new OfficialTeamResult(
                    first.Round,
                    first.TeamId,
                    first.TeamName,
                    0,
                    g.Sum(x => x.PointsAwarded));
            })
            .GroupBy(r => r.Round)
            .SelectMany(roundGroup => roundGroup
                .OrderByDescending(r => r.PointsAwarded)
                .ThenBy(r => r.TeamName)
                .Select((r, index) => r with { ChampionshipPosition = index + 1 }))
            .ToList();
    }

    private static async Task<int> ExecuteScalarIntAsync(
        SqliteConnection connection,
        string sql,
        CancellationToken ct)
    {
        await using var cmd = new SqliteCommand(sql, connection);
        var value = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        return Convert.ToInt32(value);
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
