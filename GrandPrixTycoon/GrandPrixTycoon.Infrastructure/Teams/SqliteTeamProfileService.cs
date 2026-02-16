using System.Collections.Immutable;
using System.Security.Cryptography;
using GrandPrixTycoon.Application.Teams;
using GrandPrixTycoon.Domain.Racing;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Teams
{
    public sealed class SqliteTeamProfileService : ITeamProfileService
    {
        private readonly string _databasePath;

        public SqliteTeamProfileService(string databasePath)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
        }

        public async Task<TeamProfileHeader?> GetTeamHeaderAsync(int teamId, int? seasonId = null, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            return await GetTeamHeaderByIdInternalAsync(connection, teamId, seasonId, ct).ConfigureAwait(false);
        }

        public async Task<TeamProfileHeader?> GetTeamHeaderByNormAsync(string teamNorm, int? seasonId = null, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            // First try to find a canonical team by name
            var teamId = await FindTeamIdByNormAsync(connection, teamNorm, ct).ConfigureAwait(false);
            if (teamId.HasValue)
            {
                return await GetTeamHeaderByIdInternalAsync(connection, teamId.Value, seasonId, ct).ConfigureAwait(false);
            }

            // Fallback: create header from entries data
            return await GetTeamHeaderByNormInternalAsync(connection, teamNorm, seasonId, ct).ConfigureAwait(false);
        }

        private async Task<TeamProfileHeader?> GetTeamHeaderByIdInternalAsync(
            SqliteConnection connection, int teamId, int? seasonId, CancellationToken ct)
        {
            var query = @"
                WITH season_stats AS (
                    SELECT
                        SUM(CASE WHEN res.position = '1' THEN 1 ELSE 0 END) AS wins,
                        SUM(CASE WHEN res.position IN ('1', '2', '3') THEN 1 ELSE 0 END) AS podiums
                    FROM results res
                    JOIN races r ON res.race_id = r.id
                    JOIN entry_drivers ed ON res.entry_driver_id = ed.id
                    JOIN entries ent ON ed.entry_id = ent.id
                    WHERE ent.team_id = @teamId" +
                    (seasonId.HasValue ? " AND r.season_id = @seasonId" : "") + @"
                )
                SELECT
                    t.id,
                    NULL AS team_norm,
                    t.name,
                    t.country,
                    t.[base],
                    t.photo_url,
                    @seasonId AS current_season_id,
                    COALESCE(ss.wins, 0),
                    COALESCE(ss.podiums, 0)
                FROM teams t, season_stats ss
                WHERE t.id = @teamId";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@teamId", teamId);
            if (seasonId.HasValue)
            {
                command.Parameters.AddWithValue("@seasonId", seasonId.Value);
            }
            else
            {
                command.Parameters.AddWithValue("@seasonId", DBNull.Value);
            }

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
            if (!await reader.ReadAsync(ct).ConfigureAwait(false))
                return null;

            return new TeamProfileHeader(
                TeamId: reader.IsDBNull(0) ? null : reader.GetInt32(0),
                TeamNorm: reader.IsDBNull(1) ? null : reader.GetString(1),
                TeamName: reader.IsDBNull(2) ? "Unknown Team" : reader.GetString(2),
                Country: reader.IsDBNull(3) ? null : reader.GetString(3),
                Base: reader.IsDBNull(4) ? null : reader.GetString(4),
                PhotoUrl: reader.IsDBNull(5) ? null : reader.GetString(5),
                CurrentSeasonId: reader.IsDBNull(6) ? null : reader.GetInt32(6),
                CurrentSeasonWins: reader.GetInt32(7),
                CurrentSeasonPodiums: reader.GetInt32(8));
        }

        private async Task<TeamProfileHeader?> GetTeamHeaderByNormInternalAsync(
            SqliteConnection connection, string teamNorm, int? seasonId, CancellationToken ct)
        {
            var query = @"
                WITH team_info AS (
                    SELECT DISTINCT
                        team_norm,
                        team_name
                    FROM entries
                    WHERE team_norm = @teamNorm
                    LIMIT 1
                ),
                season_stats AS (
                    SELECT
                        SUM(CASE WHEN res.position = '1' THEN 1 ELSE 0 END) AS wins,
                        SUM(CASE WHEN res.position IN ('1', '2', '3') THEN 1 ELSE 0 END) AS podiums
                    FROM results res
                    JOIN races r ON res.race_id = r.id
                    JOIN entry_drivers ed ON res.entry_driver_id = ed.id
                    JOIN entries ent ON ed.entry_id = ent.id
                    WHERE ent.team_norm = @teamNorm AND ent.team_id IS NULL" +
                    (seasonId.HasValue ? " AND r.season_id = @seasonId" : "") + @"
                )
                SELECT
                    NULL AS team_id,
                    ti.team_norm,
                    COALESCE(ti.team_name, ti.team_norm) AS team_name,
                    NULL AS country,
                    NULL AS [base],
                    NULL AS photo_url,
                    @seasonId AS current_season_id,
                    COALESCE(ss.wins, 0),
                    COALESCE(ss.podiums, 0)
                FROM team_info ti, season_stats ss";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@teamNorm", teamNorm);
            if (seasonId.HasValue)
            {
                command.Parameters.AddWithValue("@seasonId", seasonId.Value);
            }
            else
            {
                command.Parameters.AddWithValue("@seasonId", DBNull.Value);
            }

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
            if (!await reader.ReadAsync(ct).ConfigureAwait(false))
                return null;

            return new TeamProfileHeader(
                TeamId: null,
                TeamNorm: reader.IsDBNull(1) ? null : reader.GetString(1),
                TeamName: reader.IsDBNull(2) ? "Unknown Team" : reader.GetString(2),
                Country: null,
                Base: null,
                PhotoUrl: null,
                CurrentSeasonId: reader.IsDBNull(6) ? null : reader.GetInt32(6),
                CurrentSeasonWins: reader.GetInt32(7),
                CurrentSeasonPodiums: reader.GetInt32(8));
        }

        public async Task<TeamSeasonSummary?> GetSeasonSummaryAsync(int teamId, int seasonId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            return await GetSeasonSummaryInternalAsync(connection, teamId, null, seasonId, ct).ConfigureAwait(false);
        }

        public async Task<TeamSeasonSummary?> GetSeasonSummaryByNormAsync(string teamNorm, int seasonId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            // First try to find a canonical team by name
            var teamId = await FindTeamIdByNormAsync(connection, teamNorm, ct).ConfigureAwait(false);
            if (teamId.HasValue)
            {
                return await GetSeasonSummaryInternalAsync(connection, teamId.Value, null, seasonId, ct).ConfigureAwait(false);
            }

            return await GetSeasonSummaryInternalAsync(connection, null, teamNorm, seasonId, ct).ConfigureAwait(false);
        }

        private async Task<TeamSeasonSummary?> GetSeasonSummaryInternalAsync(
            SqliteConnection connection, int? teamId, string? teamNorm, int seasonId, CancellationToken ct)
        {
            var teamCondition = teamId.HasValue
                ? "ent.team_id = @teamId"
                : "(ent.team_norm = @teamNorm AND ent.team_id IS NULL)";

            var query = $@"
                WITH team_results AS (
                    SELECT
                        res.position,
                        res.is_pole_position,
                        res.is_fastest_lap
                    FROM results res
                    JOIN races r ON res.race_id = r.id
                    JOIN entry_drivers ed ON res.entry_driver_id = ed.id
                    JOIN entries ent ON ed.entry_id = ent.id
                    WHERE r.season_id = @seasonId AND {teamCondition}
                ),
                season_info AS (
                    SELECT s.id, s.year, se.id AS series_id, se.name AS series_name
                    FROM seasons s
                    JOIN series se ON s.series_id = se.id
                    WHERE s.id = @seasonId
                ),
                entries_count AS (
                    SELECT COUNT(DISTINCT ent.id) AS cnt
                    FROM entries ent
                    WHERE ent.season_id = @seasonId AND {teamCondition}
                )
                SELECT
                    si.id,
                    si.year,
                    si.series_id,
                    si.series_name,
                    ec.cnt,
                    (SELECT COUNT(*) FROM team_results) AS starts,
                    (SELECT COUNT(*) FROM team_results WHERE position = '1') AS wins,
                    (SELECT COUNT(*) FROM team_results WHERE position IN ('1', '2', '3')) AS podiums,
                    (SELECT COUNT(*) FROM team_results WHERE is_pole_position = 1) AS poles,
                    (SELECT COUNT(*) FROM team_results WHERE is_fastest_lap = 1) AS fastest_laps,
                    (SELECT COUNT(*) FROM team_results WHERE position GLOB '[0-9]*') AS finishes,
                    (SELECT COUNT(*) FROM team_results WHERE position NOT GLOB '[0-9]*') AS non_classified
                FROM season_info si, entries_count ec";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@seasonId", seasonId);
            if (teamId.HasValue)
            {
                command.Parameters.AddWithValue("@teamId", teamId.Value);
            }
            else
            {
                command.Parameters.AddWithValue("@teamNorm", teamNorm!);
            }

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
            if (!await reader.ReadAsync(ct).ConfigureAwait(false))
                return null;

            if (reader.IsDBNull(0))
                return null;

            return new TeamSeasonSummary(
                SeasonId: reader.GetInt32(0),
                Year: reader.GetInt32(1),
                SeriesId: reader.GetInt32(2),
                SeriesName: reader.IsDBNull(3) ? "Unknown Series" : reader.GetString(3),
                EntriesCount: reader.GetInt32(4),
                Starts: reader.GetInt32(5),
                Wins: reader.GetInt32(6),
                Podiums: reader.GetInt32(7),
                Poles: reader.GetInt32(8),
                FastestLaps: reader.GetInt32(9),
                Finishes: reader.GetInt32(10),
                NonClassified: reader.GetInt32(11));
        }

        public async Task<int?> GetMostRecentSeasonWithEntriesAsync(int teamId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            const string query = @"
                SELECT s.id
                FROM entries ent
                JOIN seasons s ON ent.season_id = s.id
                WHERE ent.team_id = @teamId
                ORDER BY s.year DESC
                LIMIT 1";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@teamId", teamId);

            var result = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
            return result is null or DBNull ? null : Convert.ToInt32(result);
        }

        public async Task<int?> GetMostRecentSeasonWithEntriesByNormAsync(string teamNorm, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            // First try canonical team
            var teamId = await FindTeamIdByNormAsync(connection, teamNorm, ct).ConfigureAwait(false);
            if (teamId.HasValue)
            {
                const string canonicalQuery = @"
                    SELECT s.id
                    FROM entries ent
                    JOIN seasons s ON ent.season_id = s.id
                    WHERE ent.team_id = @teamId
                    ORDER BY s.year DESC
                    LIMIT 1";

                await using var cmd = new SqliteCommand(canonicalQuery, connection);
                cmd.Parameters.AddWithValue("@teamId", teamId.Value);
                var res = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                if (res is not null and not DBNull)
                    return Convert.ToInt32(res);
            }

            // Fallback to team_norm
            const string query = @"
                SELECT s.id
                FROM entries ent
                JOIN seasons s ON ent.season_id = s.id
                WHERE ent.team_norm = @teamNorm AND ent.team_id IS NULL
                ORDER BY s.year DESC
                LIMIT 1";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@teamNorm", teamNorm);

            var result = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
            return result is null or DBNull ? null : Convert.ToInt32(result);
        }

        public async Task<IReadOnlyList<TeamFormRow>> GetFormAsync(int teamId, int seasonId, int count = 5, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            return await GetFormInternalAsync(connection, teamId, null, seasonId, count, ct).ConfigureAwait(false);
        }

        public async Task<IReadOnlyList<TeamFormRow>> GetFormByNormAsync(string teamNorm, int seasonId, int count = 5, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            var teamId = await FindTeamIdByNormAsync(connection, teamNorm, ct).ConfigureAwait(false);
            if (teamId.HasValue)
            {
                return await GetFormInternalAsync(connection, teamId.Value, null, seasonId, count, ct).ConfigureAwait(false);
            }

            return await GetFormInternalAsync(connection, null, teamNorm, seasonId, count, ct).ConfigureAwait(false);
        }

        private async Task<IReadOnlyList<TeamFormRow>> GetFormInternalAsync(
            SqliteConnection connection, int? teamId, string? teamNorm, int seasonId, int count, CancellationToken ct)
        {
            var teamCondition = teamId.HasValue
                ? "ent.team_id = @teamId"
                : "(ent.team_norm = @teamNorm AND ent.team_id IS NULL)";

            var query = $@"
                WITH race_results AS (
                    SELECT
                        r.id AS race_id,
                        r.race_name,
                        r.race_order AS round,
                        res.position,
                        CASE WHEN res.position GLOB '[0-9]*' THEN CAST(res.position AS INTEGER) ELSE NULL END AS position_num
                    FROM results res
                    JOIN races r ON res.race_id = r.id
                    JOIN entry_drivers ed ON res.entry_driver_id = ed.id
                    JOIN entries ent ON ed.entry_id = ent.id
                    WHERE r.season_id = @seasonId AND {teamCondition}
                )
                SELECT
                    race_id,
                    race_name,
                    round,
                    (SELECT position FROM race_results rr2
                     WHERE rr2.race_id = race_results.race_id
                     ORDER BY position_num ASC NULLS LAST
                     LIMIT 1) AS best_finish,
                    (SELECT COUNT(*) FROM race_results rr2
                     WHERE rr2.race_id = race_results.race_id AND position NOT GLOB '[0-9]*') AS non_classified_count
                FROM race_results
                GROUP BY race_id, race_name, round
                ORDER BY round DESC
                LIMIT @count";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@seasonId", seasonId);
            command.Parameters.AddWithValue("@count", count);
            if (teamId.HasValue)
            {
                command.Parameters.AddWithValue("@teamId", teamId.Value);
            }
            else
            {
                command.Parameters.AddWithValue("@teamNorm", teamNorm!);
            }

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<TeamFormRow>();
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                builder.Add(new TeamFormRow(
                    RaceId: reader.GetInt32(0),
                    RaceName: reader.IsDBNull(1) ? "Unknown Race" : reader.GetString(1),
                    Round: reader.GetInt32(2),
                    BestFinish: reader.IsDBNull(3) ? null : reader.GetString(3),
                    NonClassifiedCount: reader.GetInt32(4)));
            }

            return builder.ToImmutable();
        }

        public async Task<IReadOnlyList<TeamResultRow>> GetResultsAsync(TeamResultsQuery query, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            int? teamId = query.TeamId;
            string? teamNorm = query.TeamNorm;

            // If only TeamNorm provided, try to resolve to canonical team
            if (!teamId.HasValue && teamNorm != null)
            {
                teamId = await FindTeamIdByNormAsync(connection, teamNorm, ct).ConfigureAwait(false);
            }

            var teamCondition = teamId.HasValue
                ? "ent.team_id = @teamId"
                : "(ent.team_norm = @teamNorm AND ent.team_id IS NULL)";

            var filterCondition = query.Filter switch
            {
                TeamResultFilter.ClassifiedOnly => "HAVING MIN(CASE WHEN position GLOB '[0-9]*' THEN 1 ELSE 0 END) = 1",
                TeamResultFilter.NonClassifiedOnly => "HAVING MAX(CASE WHEN position NOT GLOB '[0-9]*' THEN 1 ELSE 0 END) = 1",
                _ => ""
            };

            var seasonCondition = query.SeasonId.HasValue ? "AND r.season_id = @seasonId" : "";

            var sql = $@"
                WITH race_results AS (
                    SELECT
                        r.id AS race_id,
                        r.race_name,
                        r.race_order AS round,
                        s.id AS season_id,
                        s.year,
                        se.id AS series_id,
                        se.name AS series_name,
                        res.position,
                        CASE WHEN res.position GLOB '[0-9]*' THEN CAST(res.position AS INTEGER) ELSE NULL END AS position_num,
                        res.is_pole_position,
                        res.is_fastest_lap
                    FROM results res
                    JOIN races r ON res.race_id = r.id
                    JOIN seasons s ON r.season_id = s.id
                    JOIN series se ON s.series_id = se.id
                    JOIN entry_drivers ed ON res.entry_driver_id = ed.id
                    JOIN entries ent ON ed.entry_id = ent.id
                    WHERE {teamCondition} {seasonCondition}
                )
                SELECT
                    race_id,
                    race_name,
                    round,
                    season_id,
                    year,
                    series_id,
                    series_name,
                    (SELECT position FROM race_results rr2
                     WHERE rr2.race_id = race_results.race_id
                     ORDER BY position_num ASC NULLS LAST
                     LIMIT 1) AS best_finish,
                    (SELECT MIN(position_num) FROM race_results rr2
                     WHERE rr2.race_id = race_results.race_id) AS best_finish_num,
                    SUM(CASE WHEN is_pole_position = 1 THEN 1 ELSE 0 END) AS poles_count,
                    SUM(CASE WHEN is_fastest_lap = 1 THEN 1 ELSE 0 END) AS fastest_laps_count,
                    SUM(CASE WHEN position NOT GLOB '[0-9]*' THEN 1 ELSE 0 END) AS non_classified_count,
                    COUNT(*) AS total_results
                FROM race_results
                GROUP BY race_id, race_name, round, season_id, year, series_id, series_name
                {filterCondition}
                ORDER BY year DESC, round ASC";

            await using var command = new SqliteCommand(sql, connection);
            if (teamId.HasValue)
            {
                command.Parameters.AddWithValue("@teamId", teamId.Value);
            }
            else
            {
                command.Parameters.AddWithValue("@teamNorm", teamNorm!);
            }
            if (query.SeasonId.HasValue)
            {
                command.Parameters.AddWithValue("@seasonId", query.SeasonId.Value);
            }

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<TeamResultRow>();
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                builder.Add(new TeamResultRow(
                    RaceId: reader.GetInt32(0),
                    RaceName: reader.IsDBNull(1) ? "Unknown Race" : reader.GetString(1),
                    Round: reader.GetInt32(2),
                    SeasonId: reader.GetInt32(3),
                    Year: reader.GetInt32(4),
                    SeriesId: reader.GetInt32(5),
                    SeriesName: reader.IsDBNull(6) ? "Unknown Series" : reader.GetString(6),
                    BestFinish: reader.IsDBNull(7) ? null : reader.GetString(7),
                    BestFinishNum: reader.IsDBNull(8) ? null : reader.GetInt32(8),
                    PolesCount: reader.GetInt32(9),
                    FastestLapsCount: reader.GetInt32(10),
                    NonClassifiedCount: reader.GetInt32(11),
                    TotalResults: reader.GetInt32(12)));
            }

            return builder.ToImmutable();
        }

        public async Task<IReadOnlyList<TeamSeasonOption>> GetSeasonsWithEntriesAsync(int teamId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            const string query = @"
                SELECT DISTINCT
                    s.id,
                    s.year,
                    se.id,
                    se.name
                FROM entries ent
                JOIN seasons s ON ent.season_id = s.id
                JOIN series se ON s.series_id = se.id
                WHERE ent.team_id = @teamId
                ORDER BY s.year DESC, se.name ASC";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@teamId", teamId);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<TeamSeasonOption>();
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                builder.Add(new TeamSeasonOption(
                    SeasonId: reader.GetInt32(0),
                    Year: reader.GetInt32(1),
                    SeriesId: reader.GetInt32(2),
                    SeriesName: reader.IsDBNull(3) ? "Unknown Series" : reader.GetString(3)));
            }

            return builder.ToImmutable();
        }

        public async Task<IReadOnlyList<TeamSeasonOption>> GetSeasonsWithEntriesByNormAsync(string teamNorm, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            var teamId = await FindTeamIdByNormAsync(connection, teamNorm, ct).ConfigureAwait(false);

            var query = teamId.HasValue
                ? @"
                    SELECT DISTINCT
                        s.id,
                        s.year,
                        se.id,
                        se.name
                    FROM entries ent
                    JOIN seasons s ON ent.season_id = s.id
                    JOIN series se ON s.series_id = se.id
                    WHERE ent.team_id = @teamId
                    ORDER BY s.year DESC, se.name ASC"
                : @"
                    SELECT DISTINCT
                        s.id,
                        s.year,
                        se.id,
                        se.name
                    FROM entries ent
                    JOIN seasons s ON ent.season_id = s.id
                    JOIN series se ON s.series_id = se.id
                    WHERE ent.team_norm = @teamNorm AND ent.team_id IS NULL
                    ORDER BY s.year DESC, se.name ASC";

            await using var command = new SqliteCommand(query, connection);
            if (teamId.HasValue)
            {
                command.Parameters.AddWithValue("@teamId", teamId.Value);
            }
            else
            {
                command.Parameters.AddWithValue("@teamNorm", teamNorm);
            }

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<TeamSeasonOption>();
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                builder.Add(new TeamSeasonOption(
                    SeasonId: reader.GetInt32(0),
                    Year: reader.GetInt32(1),
                    SeriesId: reader.GetInt32(2),
                    SeriesName: reader.IsDBNull(3) ? "Unknown Series" : reader.GetString(3)));
            }

            return builder.ToImmutable();
        }

        public async Task<IReadOnlyList<TeamLineupEntry>> GetLineupAsync(int teamId, int seasonId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            return await GetLineupInternalAsync(connection, teamId, null, seasonId, ct).ConfigureAwait(false);
        }

        public async Task<IReadOnlyList<TeamLineupEntry>> GetLineupByNormAsync(string teamNorm, int seasonId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            var teamId = await FindTeamIdByNormAsync(connection, teamNorm, ct).ConfigureAwait(false);
            if (teamId.HasValue)
            {
                return await GetLineupInternalAsync(connection, teamId.Value, null, seasonId, ct).ConfigureAwait(false);
            }

            return await GetLineupInternalAsync(connection, null, teamNorm, seasonId, ct).ConfigureAwait(false);
        }

        private async Task<IReadOnlyList<TeamLineupEntry>> GetLineupInternalAsync(
            SqliteConnection connection, int? teamId, string? teamNorm, int seasonId, CancellationToken ct)
        {
            var teamCondition = teamId.HasValue
                ? "ent.team_id = @teamId"
                : "(ent.team_norm = @teamNorm AND ent.team_id IS NULL)";

            // First, get all entries
            var entriesQuery = $@"
                SELECT DISTINCT
                    ent.id,
                    ent.car_number
                FROM entries ent
                WHERE ent.season_id = @seasonId AND {teamCondition}
                ORDER BY ent.car_number";

            await using var entriesCommand = new SqliteCommand(entriesQuery, connection);
            entriesCommand.Parameters.AddWithValue("@seasonId", seasonId);
            if (teamId.HasValue)
            {
                entriesCommand.Parameters.AddWithValue("@teamId", teamId.Value);
            }
            else
            {
                entriesCommand.Parameters.AddWithValue("@teamNorm", teamNorm!);
            }

            var entries = new List<(int EntryId, string? CarNumber)>();
            await using (var reader = await entriesCommand.ExecuteReaderAsync(ct).ConfigureAwait(false))
            {
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    entries.Add((reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetString(1)));
                }
            }

            // Then, get drivers for all entries
            var driversQuery = $@"
                SELECT
                    ed.entry_id,
                    d.pageid,
                    COALESCE(d.full_name,
                        CASE
                            WHEN d.first_name IS NOT NULL AND d.last_name IS NOT NULL THEN d.first_name || ' ' || d.last_name
                            WHEN d.first_name IS NOT NULL THEN d.first_name
                            WHEN d.last_name IS NOT NULL THEN d.last_name
                            ELSE COALESCE(d.title, ed.driver_title, 'Unknown Driver')
                        END) AS driver_name,
                    ed.position
                FROM entry_drivers ed
                JOIN entries ent ON ed.entry_id = ent.id
                LEFT JOIN drivers d ON ed.driver_id = d.id OR ed.driver_pageid = d.pageid
                WHERE ent.season_id = @seasonId AND {teamCondition}
                ORDER BY ed.entry_id, ed.position";

            await using var driversCommand = new SqliteCommand(driversQuery, connection);
            driversCommand.Parameters.AddWithValue("@seasonId", seasonId);
            if (teamId.HasValue)
            {
                driversCommand.Parameters.AddWithValue("@teamId", teamId.Value);
            }
            else
            {
                driversCommand.Parameters.AddWithValue("@teamNorm", teamNorm!);
            }

            var driversByEntry = new Dictionary<int, List<TeamLineupDriver>>();
            await using (var reader = await driversCommand.ExecuteReaderAsync(ct).ConfigureAwait(false))
            {
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    var entryId = reader.GetInt32(0);
                    var pageId = reader.IsDBNull(1) ? (int?)null : reader.GetInt32(1);
                    var driverName = reader.IsDBNull(2) ? "Unknown Driver" : reader.GetString(2);
                    var position = reader.IsDBNull(3) ? null : reader.GetString(3);

                    if (!driversByEntry.TryGetValue(entryId, out var list))
                    {
                        list = new List<TeamLineupDriver>();
                        driversByEntry[entryId] = list;
                    }

                    list.Add(new TeamLineupDriver(
                        DriverId: pageId.HasValue ? GenerateGuidFromPageId(pageId.Value) : null,
                        DriverName: driverName,
                        Position: position));
                }
            }

            var builder = ImmutableList.CreateBuilder<TeamLineupEntry>();
            foreach (var entry in entries)
            {
                var drivers = driversByEntry.TryGetValue(entry.EntryId, out var driverList)
                    ? driverList.ToImmutableList()
                    : ImmutableList<TeamLineupDriver>.Empty;

                builder.Add(new TeamLineupEntry(
                    EntryId: entry.EntryId,
                    CarNumber: entry.CarNumber,
                    Drivers: drivers));
            }

            return builder.ToImmutable();
        }

        public async Task<IReadOnlyList<TeamHistoryEntry>> GetHistoryAsync(int teamId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            return await GetHistoryInternalAsync(connection, teamId, null, ct).ConfigureAwait(false);
        }

        public async Task<IReadOnlyList<TeamHistoryEntry>> GetHistoryByNormAsync(string teamNorm, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            var teamId = await FindTeamIdByNormAsync(connection, teamNorm, ct).ConfigureAwait(false);
            if (teamId.HasValue)
            {
                return await GetHistoryInternalAsync(connection, teamId.Value, null, ct).ConfigureAwait(false);
            }

            return await GetHistoryInternalAsync(connection, null, teamNorm, ct).ConfigureAwait(false);
        }

        private async Task<IReadOnlyList<TeamHistoryEntry>> GetHistoryInternalAsync(
            SqliteConnection connection, int? teamId, string? teamNorm, CancellationToken ct)
        {
            var teamCondition = teamId.HasValue
                ? "ent.team_id = @teamId"
                : "(ent.team_norm = @teamNorm AND ent.team_id IS NULL)";

            var query = $@"
                WITH season_entries AS (
                    SELECT
                        s.id AS season_id,
                        s.year,
                        se.id AS series_id,
                        se.name AS series_name,
                        COUNT(DISTINCT ent.id) AS entries_count
                    FROM entries ent
                    JOIN seasons s ON ent.season_id = s.id
                    JOIN series se ON s.series_id = se.id
                    WHERE {teamCondition}
                    GROUP BY s.id, s.year, se.id, se.name
                ),
                season_stats AS (
                    SELECT
                        r.season_id,
                        SUM(CASE WHEN res.position = '1' THEN 1 ELSE 0 END) AS wins,
                        SUM(CASE WHEN res.position IN ('1', '2', '3') THEN 1 ELSE 0 END) AS podiums
                    FROM results res
                    JOIN races r ON res.race_id = r.id
                    JOIN entry_drivers ed ON res.entry_driver_id = ed.id
                    JOIN entries ent ON ed.entry_id = ent.id
                    WHERE {teamCondition}
                    GROUP BY r.season_id
                )
                SELECT
                    se.season_id,
                    se.year,
                    se.series_id,
                    se.series_name,
                    se.entries_count,
                    COALESCE(ss.wins, 0) AS wins,
                    COALESCE(ss.podiums, 0) AS podiums
                FROM season_entries se
                LEFT JOIN season_stats ss ON se.season_id = ss.season_id
                ORDER BY se.year DESC, se.series_name ASC";

            await using var command = new SqliteCommand(query, connection);
            if (teamId.HasValue)
            {
                command.Parameters.AddWithValue("@teamId", teamId.Value);
            }
            else
            {
                command.Parameters.AddWithValue("@teamNorm", teamNorm!);
            }

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<TeamHistoryEntry>();
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                builder.Add(new TeamHistoryEntry(
                    SeasonId: reader.GetInt32(0),
                    Year: reader.GetInt32(1),
                    SeriesId: reader.GetInt32(2),
                    SeriesName: reader.IsDBNull(3) ? "Unknown Series" : reader.GetString(3),
                    EntriesCount: reader.GetInt32(4),
                    Wins: reader.GetInt32(5),
                    Podiums: reader.GetInt32(6)));
            }

            return builder.ToImmutable();
        }

        public async Task<IReadOnlyList<TeamSearchResult>> SearchTeamsAsync(string searchTerm, int maxResults = 20, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            // Search canonical teams first, then entry-only teams
            const string query = @"
                SELECT
                    t.id AS team_id,
                    NULL AS team_norm,
                    t.name AS team_name,
                    t.country
                FROM teams t
                WHERE t.name LIKE @searchTerm COLLATE NOCASE

                UNION

                SELECT
                    NULL AS team_id,
                    ent.team_norm,
                    COALESCE(ent.team_name, ent.team_norm) AS team_name,
                    NULL AS country
                FROM (
                    SELECT DISTINCT team_norm, team_name
                    FROM entries
                    WHERE team_id IS NULL
                        AND team_norm IS NOT NULL
                        AND (team_name LIKE @searchTerm COLLATE NOCASE OR team_norm LIKE @searchTerm COLLATE NOCASE)
                ) ent
                WHERE NOT EXISTS (
                    SELECT 1 FROM teams t WHERE t.name LIKE @searchTerm COLLATE NOCASE AND UPPER(TRIM(t.name)) = ent.team_norm
                )

                ORDER BY team_name COLLATE NOCASE ASC
                LIMIT @maxResults";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@searchTerm", $"%{searchTerm}%");
            command.Parameters.AddWithValue("@maxResults", maxResults);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<TeamSearchResult>();
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                builder.Add(new TeamSearchResult(
                    TeamId: reader.IsDBNull(0) ? null : reader.GetInt32(0),
                    TeamNorm: reader.IsDBNull(1) ? null : reader.GetString(1),
                    TeamName: reader.IsDBNull(2) ? "Unknown Team" : reader.GetString(2),
                    Country: reader.IsDBNull(3) ? null : reader.GetString(3)));
            }

            return builder.ToImmutable();
        }

        private async Task<int?> FindTeamIdByNormAsync(SqliteConnection connection, string teamNorm, CancellationToken ct)
        {
            const string query = @"
                SELECT id
                FROM teams
                WHERE UPPER(TRIM(name)) = @teamNorm
                LIMIT 1";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@teamNorm", teamNorm.Trim().ToUpperInvariant());

            var result = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
            return result is null or DBNull ? null : Convert.ToInt32(result);
        }

        private static Guid GenerateGuidFromPageId(int pageId)
        {
            var bytes = BitConverter.GetBytes(pageId);
            var hash = MD5.HashData(bytes);
            return new Guid(hash);
        }
    }
}
