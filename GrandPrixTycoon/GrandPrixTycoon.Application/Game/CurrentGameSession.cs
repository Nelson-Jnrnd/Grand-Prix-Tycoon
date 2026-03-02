using GrandPrixTycoon.Domain.Game;

namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// Singleton ambient service that holds the currently active game session context.
/// Safe for MAUI single-user apps (singleton lifetime).
/// </summary>
public sealed class CurrentGameSession : ICurrentGameSession
{
    private GameSession? _session;

    public event Action? OnSessionChanged;

    public Guid GameId => _session?.Id ?? Guid.Empty;
    public string TeamName => _session?.TeamName ?? string.Empty;
    public string SeriesName => _session?.SeriesName ?? string.Empty;
    public bool IsSet => _session is not null;

    public void Set(GameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        OnSessionChanged?.Invoke();
    }

    public void Clear()
    {
        _session = null;
        OnSessionChanged?.Invoke();
    }
}
