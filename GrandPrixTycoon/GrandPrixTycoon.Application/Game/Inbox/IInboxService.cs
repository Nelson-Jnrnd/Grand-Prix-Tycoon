namespace GrandPrixTycoon.Application.Game.Inbox;

public interface IInboxService
{
    Task<InboxIndexVm> GetInboxAsync(Guid gameId, CancellationToken ct = default);
    Task<int> GetUnreadCountAsync(Guid gameId, CancellationToken ct = default);
    Task MarkReadAsync(Guid gameId, Guid itemId, CancellationToken ct = default);
    Task MarkAllReadAsync(Guid gameId, CancellationToken ct = default);
    Task AddItemAsync(Guid gameId, int teamId, string title, string body, string severity, string? deepLinkSegment = null, CancellationToken ct = default);
}
