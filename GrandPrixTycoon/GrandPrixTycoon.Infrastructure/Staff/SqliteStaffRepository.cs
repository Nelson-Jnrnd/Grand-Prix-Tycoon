using System.Text.Json;
using GrandPrixTycoon.Application.Game.Staff;
using GrandPrixTycoon.Domain.Management.Countries;
using GrandPrixTycoon.Domain.Management.Personnel;
using GrandPrixTycoon.Infrastructure.Contracts;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Staff;

public sealed class SqliteStaffRepository : IStaffRepository
{
    private readonly SqliteGameStateDatabase _db;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public SqliteStaffRepository(SqliteGameStateDatabase db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<StaffMember?> GetByIdAsync(Guid gameId, Guid staffId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            SELECT id, team_id, first_name, last_name, date_of_birth, nationality, gender, role, core_skills_json, domain_skills_json
            FROM staff_members WHERE id = @id";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", staffId.ToString());
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);

        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
            return null;

        return ReadStaffMember(reader);
    }

    public async Task<IReadOnlyList<StaffMember>> GetByTeamIdAsync(Guid gameId, int teamId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            SELECT id, team_id, first_name, last_name, date_of_birth, nationality, gender, role, core_skills_json, domain_skills_json
            FROM staff_members WHERE team_id = @teamId ORDER BY role";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@teamId", teamId);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);

        var results = new List<StaffMember>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
            results.Add(ReadStaffMember(reader));
        return results;
    }

    public async Task<IReadOnlyList<StaffMember>> GetUnassignedAsync(Guid gameId, CancellationToken ct = default)
    {
        return await GetByTeamIdAsync(gameId, 0, ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<StaffMember>> GetAllAsync(Guid gameId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            SELECT id, team_id, first_name, last_name, date_of_birth, nationality, gender, role, core_skills_json, domain_skills_json
            FROM staff_members ORDER BY team_id, role";
        await using var cmd = new SqliteCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);

        var results = new List<StaffMember>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
            results.Add(ReadStaffMember(reader));
        return results;
    }

    public async Task AddAsync(Guid gameId, int teamId, StaffMember staff, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(staff);
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            INSERT INTO staff_members (id, team_id, first_name, last_name, date_of_birth, nationality, gender, role, core_skills_json, domain_skills_json)
            VALUES (@id, @teamId, @firstName, @lastName, @dob, @nationality, @gender, @role, @coreSkills, @domainSkills)";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", staff.Id.ToString());
        cmd.Parameters.AddWithValue("@teamId", teamId);
        cmd.Parameters.AddWithValue("@firstName", staff.FirstName);
        cmd.Parameters.AddWithValue("@lastName", staff.LastName);
        cmd.Parameters.AddWithValue("@dob", staff.DateOfBirth.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("@nationality", staff.Nationality.Value);
        cmd.Parameters.AddWithValue("@gender", (int)staff.Gender);
        cmd.Parameters.AddWithValue("@role", (int)staff.Role);
        cmd.Parameters.AddWithValue("@coreSkills", SerializeCoreSkills(staff.Skills));
        cmd.Parameters.AddWithValue("@domainSkills", SerializeDomainSkills(staff.Skills));
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task UpdateTeamIdAsync(Guid gameId, Guid staffId, int newTeamId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = "UPDATE staff_members SET team_id = @teamId WHERE id = @id";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", staffId.ToString());
        cmd.Parameters.AddWithValue("@teamId", newTeamId);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task DeleteAsync(Guid gameId, Guid staffId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = "DELETE FROM staff_members WHERE id = @id";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", staffId.ToString());
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static StaffMember ReadStaffMember(SqliteDataReader reader)
    {
        var id = Guid.Parse(reader.GetString(0));
        // team_id at index 1 — not stored on StaffMember domain object
        var firstName = reader.GetString(2);
        var lastName = reader.GetString(3);
        var dob = DateOnly.Parse(reader.GetString(4));
        var nationality = new Iso2(reader.GetString(5));
        var gender = (Gender)reader.GetInt32(6);
        var role = (StaffRole)reader.GetInt32(7);
        var coreSkillsJson = reader.GetString(8);
        var domainSkillsJson = reader.GetString(9);

        var coreSkills = DeserializeCoreSkills(coreSkillsJson);
        var domainSkills = DeserializeDomainSkills(domainSkillsJson);
        var skillSet = new SkillSet(coreSkills, domainSkills);

        return new StaffMember(id, firstName, lastName, dob, nationality, gender, role, skillSet);
    }

    private static string SerializeCoreSkills(SkillSet skills)
    {
        var dict = skills.CoreSkills.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value);
        return JsonSerializer.Serialize(dict, JsonOptions);
    }

    private static string SerializeDomainSkills(SkillSet skills)
    {
        var dict = skills.DomainSkills.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value);
        return JsonSerializer.Serialize(dict, JsonOptions);
    }

    private static Dictionary<CoreSkill, int> DeserializeCoreSkills(string json)
    {
        var raw = JsonSerializer.Deserialize<Dictionary<string, int>>(json, JsonOptions) ?? [];
        var result = new Dictionary<CoreSkill, int>();
        foreach (var (key, value) in raw)
        {
            if (Enum.TryParse<CoreSkill>(key, ignoreCase: true, out var skill))
                result[skill] = value;
        }
        return result;
    }

    private static Dictionary<DomainSkill, int> DeserializeDomainSkills(string json)
    {
        var raw = JsonSerializer.Deserialize<Dictionary<string, int>>(json, JsonOptions) ?? [];
        var result = new Dictionary<DomainSkill, int>();
        foreach (var (key, value) in raw)
        {
            if (Enum.TryParse<DomainSkill>(key, ignoreCase: true, out var skill))
                result[skill] = value;
        }
        return result;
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
