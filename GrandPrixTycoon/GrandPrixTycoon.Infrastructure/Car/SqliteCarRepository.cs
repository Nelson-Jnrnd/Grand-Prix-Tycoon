using System.Text.Json;
using GrandPrixTycoon.Application.Game.Car;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Infrastructure.Contracts;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Car;

public sealed class SqliteCarRepository : ICarRepository
{
    private readonly SqliteGameStateDatabase _db;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public SqliteCarRepository(SqliteGameStateDatabase db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    // ── Parts ─────────────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<PartSpec>> GetPartsForTeamAsync(
        Guid gameId, int teamId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var conn = OpenConnection(gameId);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        // Latest version per category
        const string sql = @"
            SELECT p.id, p.team_id, p.category, p.version, p.name,
                   p.attribute_contributions_json, p.reliability_rating,
                   p.introduced_date, p.origin_project_id
            FROM car_parts p
            INNER JOIN (
                SELECT team_id, category, MAX(version) AS max_version
                FROM car_parts
                WHERE team_id = @teamId
                GROUP BY team_id, category
            ) latest ON p.team_id = latest.team_id
                    AND p.category = latest.category
                    AND p.version = latest.max_version
            ORDER BY p.category";

        await using var cmd = new SqliteCommand(sql, conn);
        cmd.Parameters.AddWithValue("@teamId", teamId);
        return await ReadPartsAsync(cmd, ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<PartSpec>> GetPartHistoryForTeamAsync(
        Guid gameId, int teamId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var conn = OpenConnection(gameId);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            SELECT id, team_id, category, version, name,
                   attribute_contributions_json, reliability_rating,
                   introduced_date, origin_project_id
            FROM car_parts
            WHERE team_id = @teamId
            ORDER BY category, version DESC";

        await using var cmd = new SqliteCommand(sql, conn);
        cmd.Parameters.AddWithValue("@teamId", teamId);
        return await ReadPartsAsync(cmd, ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<PartSpec>> GetAllPartsAsync(
        Guid gameId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var conn = OpenConnection(gameId);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            SELECT id, team_id, category, version, name,
                   attribute_contributions_json, reliability_rating,
                   introduced_date, origin_project_id
            FROM car_parts ORDER BY team_id, category, version";

        await using var cmd = new SqliteCommand(sql, conn);
        return await ReadPartsAsync(cmd, ct).ConfigureAwait(false);
    }

    public async Task AddPartAsync(Guid gameId, PartSpec part, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(part);
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var conn = OpenConnection(gameId);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            INSERT INTO car_parts
                (id, team_id, category, version, name,
                 attribute_contributions_json, reliability_rating,
                 introduced_date, origin_project_id)
            VALUES
                (@id, @teamId, @category, @version, @name,
                 @attrJson, @reliability, @introduced, @projectId)";

        await using var cmd = new SqliteCommand(sql, conn);
        BindPartParams(cmd, part);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task UpdatePartAsync(Guid gameId, PartSpec part, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(part);
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var conn = OpenConnection(gameId);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            UPDATE car_parts SET
                team_id = @teamId, category = @category,
                version = @version, name = @name,
                attribute_contributions_json = @attrJson,
                reliability_rating = @reliability,
                introduced_date = @introduced,
                origin_project_id = @projectId
            WHERE id = @id";

        await using var cmd = new SqliteCommand(sql, conn);
        BindPartParams(cmd, part);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    // ── Projects ──────────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<DevelopmentProject>> GetProjectsForTeamAsync(
        Guid gameId, int teamId, ProjectStatus? statusFilter = null,
        CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var conn = OpenConnection(gameId);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        var sql = @"
            SELECT id, team_id, name, target_part_category, area,
                   start_date, expected_completion_date,
                   actual_completion_date, estimated_cost,
                   actual_cost_so_far, expected_gain, actual_gain,
                   status, capacity_cost, execution_plan_json, outcome_breakdown_json
            FROM development_projects
            WHERE team_id = @teamId";

        if (statusFilter.HasValue)
            sql += " AND status = @status";

        sql += " ORDER BY start_date DESC";

        await using var cmd = new SqliteCommand(sql, conn);
        cmd.Parameters.AddWithValue("@teamId", teamId);
        if (statusFilter.HasValue)
            cmd.Parameters.AddWithValue("@status", (int)statusFilter.Value);

        return await ReadProjectsAsync(cmd, ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DevelopmentProject>> GetAllActiveProjectsAsync(
        Guid gameId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var conn = OpenConnection(gameId);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            SELECT id, team_id, name, target_part_category, area,
                   start_date, expected_completion_date,
                   actual_completion_date, estimated_cost,
                   actual_cost_so_far, expected_gain, actual_gain,
                   status, capacity_cost, execution_plan_json, outcome_breakdown_json
            FROM development_projects
            WHERE status = 0
            ORDER BY team_id, start_date";

        await using var cmd = new SqliteCommand(sql, conn);
        return await ReadProjectsAsync(cmd, ct).ConfigureAwait(false);
    }

    public async Task<DevelopmentProject?> GetProjectByIdAsync(
        Guid gameId, Guid projectId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var conn = OpenConnection(gameId);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            SELECT id, team_id, name, target_part_category, area,
                   start_date, expected_completion_date,
                   actual_completion_date, estimated_cost,
                   actual_cost_so_far, expected_gain, actual_gain,
                   status, capacity_cost, execution_plan_json, outcome_breakdown_json
            FROM development_projects WHERE id = @id";

        await using var cmd = new SqliteCommand(sql, conn);
        cmd.Parameters.AddWithValue("@id", projectId.ToString());
        var results = await ReadProjectsAsync(cmd, ct).ConfigureAwait(false);
        return results.Count > 0 ? results[0] : null;
    }

    public async Task AddProjectAsync(
        Guid gameId, DevelopmentProject project, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var conn = OpenConnection(gameId);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            INSERT INTO development_projects
                (id, team_id, name, target_part_category, area,
                 start_date, expected_completion_date,
                 actual_completion_date, estimated_cost,
                 actual_cost_so_far, expected_gain, actual_gain,
                 status, capacity_cost, execution_plan_json, outcome_breakdown_json)
            VALUES
                (@id, @teamId, @name, @targetCat, @area,
                 @startDate, @expectedDate, @actualDate,
                 @estimatedCost, @actualCost, @expectedGain,
                 @actualGain, @status, @capacityCost, @executionPlanJson, @outcomeBreakdownJson)";

        await using var cmd = new SqliteCommand(sql, conn);
        BindProjectParams(cmd, project);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task UpdateProjectAsync(
        Guid gameId, DevelopmentProject project, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var conn = OpenConnection(gameId);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            UPDATE development_projects SET
                team_id = @teamId, name = @name,
                target_part_category = @targetCat, area = @area,
                start_date = @startDate,
                expected_completion_date = @expectedDate,
                actual_completion_date = @actualDate,
                estimated_cost = @estimatedCost,
                actual_cost_so_far = @actualCost,
                expected_gain = @expectedGain,
                actual_gain = @actualGain,
                status = @status,
                capacity_cost = @capacityCost,
                execution_plan_json = @executionPlanJson,
                outcome_breakdown_json = @outcomeBreakdownJson
            WHERE id = @id";

        await using var cmd = new SqliteCommand(sql, conn);
        BindProjectParams(cmd, project);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string SerializeContributions(IReadOnlyDictionary<CarAttribute, int> contributions)
    {
        var dict = contributions.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value);
        return JsonSerializer.Serialize(dict, JsonOptions);
    }

    private static Dictionary<CarAttribute, int> DeserializeContributions(string json)
    {
        var raw = JsonSerializer.Deserialize<Dictionary<string, int>>(json, JsonOptions) ?? [];
        var result = new Dictionary<CarAttribute, int>();
        foreach (var (key, value) in raw)
        {
            if (Enum.TryParse<CarAttribute>(key, ignoreCase: true, out var attr))
                result[attr] = value;
        }
        return result;
    }

    private static async Task<IReadOnlyList<PartSpec>> ReadPartsAsync(
        SqliteCommand cmd, CancellationToken ct)
    {
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        var results = new List<PartSpec>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(new PartSpec(
                Guid.Parse(reader.GetString(0)),
                reader.GetInt32(1),
                (PartCategory)reader.GetInt32(2),
                reader.GetInt32(3),
                reader.GetString(4),
                DeserializeContributions(reader.GetString(5)),
                reader.GetInt32(6),
                DateOnly.Parse(reader.GetString(7)),
                reader.IsDBNull(8) ? null : Guid.Parse(reader.GetString(8))
            ));
        }
        return results;
    }

    private static async Task<IReadOnlyList<DevelopmentProject>> ReadProjectsAsync(
        SqliteCommand cmd, CancellationToken ct)
    {
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        var results = new List<DevelopmentProject>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(new DevelopmentProject(
                Guid.Parse(reader.GetString(0)),                                               // id
                reader.GetInt32(1),                                                             // teamId
                reader.GetString(2),                                                            // name
                reader.IsDBNull(3) ? null : (PartCategory)reader.GetInt32(3),                 // targetPartCategory
                (DevelopmentArea)reader.GetInt32(4),                                           // area
                DateOnly.Parse(reader.GetString(5)),                                           // startDate
                DateOnly.Parse(reader.GetString(6)),                                           // expectedCompletionDate
                (decimal)reader.GetDouble(8),                                                  // estimatedCost [col 8]
                reader.GetInt32(10),                                                            // expectedGain [col 10]
                reader.GetInt32(13),                                                            // capacityCost [col 13]
                (ProjectStatus)reader.GetInt32(12),                                            // status [col 12]
                (decimal)reader.GetDouble(9),                                                  // actualCostSoFar [col 9]
                reader.IsDBNull(7) ? null : DateOnly.Parse(reader.GetString(7)),              // actualCompletionDate [col 7]
                reader.IsDBNull(11) ? null : reader.GetInt32(11),                             // actualGain [col 11]
                DeserializeValue<DevelopmentExecutionPlan>(reader, 14),
                DeserializeValue<DevelopmentOutcomeBreakdown>(reader, 15)
            ));
        }
        return results;
    }

    private static void BindPartParams(SqliteCommand cmd, PartSpec part)
    {
        cmd.Parameters.AddWithValue("@id", part.Id.ToString());
        cmd.Parameters.AddWithValue("@teamId", part.TeamId);
        cmd.Parameters.AddWithValue("@category", (int)part.Category);
        cmd.Parameters.AddWithValue("@version", part.Version);
        cmd.Parameters.AddWithValue("@name", part.Name);
        cmd.Parameters.AddWithValue("@attrJson", SerializeContributions(part.AttributeContributions));
        cmd.Parameters.AddWithValue("@reliability", part.ReliabilityRating);
        cmd.Parameters.AddWithValue("@introduced", part.IntroducedDate.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("@projectId",
            part.OriginProjectId.HasValue ? part.OriginProjectId.Value.ToString() : DBNull.Value);
    }

    private static void BindProjectParams(SqliteCommand cmd, DevelopmentProject p)
    {
        cmd.Parameters.AddWithValue("@id", p.Id.ToString());
        cmd.Parameters.AddWithValue("@teamId", p.TeamId);
        cmd.Parameters.AddWithValue("@name", p.Name);
        cmd.Parameters.AddWithValue("@targetCat",
            p.TargetPartCategory.HasValue ? (int)p.TargetPartCategory.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("@area", (int)p.Area);
        cmd.Parameters.AddWithValue("@startDate", p.StartDate.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("@expectedDate", p.ExpectedCompletionDate.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("@actualDate",
            p.ActualCompletionDate.HasValue
                ? p.ActualCompletionDate.Value.ToString("yyyy-MM-dd")
                : DBNull.Value);
        cmd.Parameters.AddWithValue("@estimatedCost", (double)p.EstimatedCost);
        cmd.Parameters.AddWithValue("@actualCost", (double)p.ActualCostSoFar);
        cmd.Parameters.AddWithValue("@expectedGain", p.ExpectedGain);
        cmd.Parameters.AddWithValue("@actualGain",
            p.ActualGain.HasValue ? p.ActualGain.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("@status", (int)p.Status);
        cmd.Parameters.AddWithValue("@capacityCost", p.CapacityCost);
        cmd.Parameters.AddWithValue("@executionPlanJson",
            p.ExecutionPlan is null ? DBNull.Value : SerializeValue(p.ExecutionPlan));
        cmd.Parameters.AddWithValue("@outcomeBreakdownJson",
            p.OutcomeBreakdown is null ? DBNull.Value : SerializeValue(p.OutcomeBreakdown));
    }

    private static string SerializeValue<T>(T value) =>
        JsonSerializer.Serialize(value, JsonOptions);

    private static T? DeserializeValue<T>(SqliteDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
            return default;

        return JsonSerializer.Deserialize<T>(reader.GetString(ordinal), JsonOptions);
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
