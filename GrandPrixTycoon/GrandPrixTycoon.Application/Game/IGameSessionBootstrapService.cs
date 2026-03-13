using GrandPrixTycoon.Domain.Game;

namespace GrandPrixTycoon.Application.Game;

public interface IGameSessionBootstrapService
{
    Task<GameSession?> EnterGameAsync(Guid gameId, CancellationToken ct = default);
}
