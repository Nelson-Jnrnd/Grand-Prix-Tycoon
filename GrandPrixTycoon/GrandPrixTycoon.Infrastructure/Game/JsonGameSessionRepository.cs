using System.Text.Json;
using System.Text.Json.Serialization;
using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Infrastructure.Game.Json;

namespace GrandPrixTycoon.Infrastructure.Game;

public sealed class JsonGameSessionRepository : IGameSessionRepository
{
    private readonly IGameSessionStore _store;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly JsonSerializerOptions _options;

    public JsonGameSessionRepository(IGameSessionStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));

        _options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };
        _options.Converters.Add(new JsonStringEnumConverter());
    }

    public async Task<GameSession?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var doc = await ReadAsync(ct).ConfigureAwait(false);
            var record = doc.Sessions.FirstOrDefault(s => s.Id == id);
            return record is null ? null : MapToDomain(record);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<IReadOnlyList<GameSession>> GetAllAsync(CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var doc = await ReadAsync(ct).ConfigureAwait(false);
            return doc.Sessions
                .OrderByDescending(s => s.LastPlayedAt)
                .Select(MapToDomain)
                .ToList();
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<GameSession?> GetMostRecentActiveAsync(CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var doc = await ReadAsync(ct).ConfigureAwait(false);
            var record = doc.Sessions
                .Where(s => s.Status == GameStatus.Active)
                .OrderByDescending(s => s.LastPlayedAt)
                .FirstOrDefault();
            return record is null ? null : MapToDomain(record);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task AddAsync(GameSession session, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(session);

        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var doc = await ReadAsync(ct).ConfigureAwait(false);
            if (doc.Sessions.Any(s => s.Id == session.Id))
                throw new InvalidOperationException($"Game session {session.Id} already exists.");

            doc.Sessions.Add(MapToRecord(session));
            await WriteAsync(doc, ct).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task UpdateAsync(GameSession session, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(session);

        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var doc = await ReadAsync(ct).ConfigureAwait(false);
            var index = doc.Sessions.FindIndex(s => s.Id == session.Id);
            if (index < 0)
                throw new InvalidOperationException($"Game session {session.Id} not found.");

            doc.Sessions[index] = MapToRecord(session);
            await WriteAsync(doc, ct).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var doc = await ReadAsync(ct).ConfigureAwait(false);
            var index = doc.Sessions.FindIndex(s => s.Id == id);
            if (index >= 0)
            {
                doc.Sessions.RemoveAt(index);
                await WriteAsync(doc, ct).ConfigureAwait(false);
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<GameSessionDocument> ReadAsync(CancellationToken ct)
    {
        await _store.EnsureInitializedAsync(ct).ConfigureAwait(false);
        await using var stream = await _store.OpenReadAsync(ct).ConfigureAwait(false);
        var doc = await JsonSerializer.DeserializeAsync<GameSessionDocument>(stream, _options, ct).ConfigureAwait(false);
        return doc ?? new GameSessionDocument();
    }

    private async Task WriteAsync(GameSessionDocument document, CancellationToken ct)
    {
        await using var stream = await _store.OpenWriteAsync(ct).ConfigureAwait(false);
        await JsonSerializer.SerializeAsync(stream, document, _options, ct).ConfigureAwait(false);
    }

    private static GameSessionRecord MapToRecord(GameSession session) => new()
    {
        Id = session.Id,
        Name = session.Name,
        SeriesId = session.SeriesId,
        SeriesName = session.SeriesName,
        TeamId = session.TeamId,
        TeamName = session.TeamName,
        CurrentDate = session.CurrentDate,
        CurrentSeasonId = session.CurrentSeasonId,
        Status = session.Status,
        Phase = session.Phase,
        CurrentRound = session.CurrentRound,
        CreatedAt = session.CreatedAt,
        LastPlayedAt = session.LastPlayedAt
    };

    private static GameSession MapToDomain(GameSessionRecord record) =>
        new(
            record.Id,
            record.Name,
            record.SeriesId,
            record.SeriesName,
            record.TeamId,
            record.TeamName,
            record.CurrentDate,
            record.CurrentSeasonId,
            record.Status,
            record.CreatedAt,
            record.LastPlayedAt,
            record.Phase,
            record.CurrentRound);
}
