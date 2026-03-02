using GrandPrixTycoon.Domain.Management.Inbox;

namespace GrandPrixTycoon.Application.Inbox;

public interface IInboxRepository
{
    Task<IReadOnlyList<InboxMessage>> GetByTeamIdAsync(Guid gameId, int teamId, CancellationToken ct = default);
    Task<int> GetUnreadCountAsync(Guid gameId, int teamId, CancellationToken ct = default);
    Task AddAsync(Guid gameId, InboxMessage message, CancellationToken ct = default);
    Task MarkReadAsync(Guid gameId, Guid messageId, CancellationToken ct = default);
    Task MarkAllReadAsync(Guid gameId, int teamId, CancellationToken ct = default);
}
