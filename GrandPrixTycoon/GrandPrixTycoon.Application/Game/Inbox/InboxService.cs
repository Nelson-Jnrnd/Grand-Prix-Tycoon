using GrandPrixTycoon.Application.Inbox;
using GrandPrixTycoon.Domain.Management.Inbox;

namespace GrandPrixTycoon.Application.Game.Inbox;

public sealed class InboxService : IInboxService
{
    private readonly IInboxRepository _repository;
    private readonly IGameSessionService _sessionService;

    public InboxService(IInboxRepository repository, IGameSessionService sessionService)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
    }

    public async Task<InboxIndexVm> GetInboxAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var messages = await _repository.GetByTeamIdAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var unread = messages.Count(m => !m.IsRead);

        var items = messages
            .OrderByDescending(m => m.CreatedAt)
            .Select(MapToVm)
            .ToList();

        return new InboxIndexVm(items, unread);
    }

    public async Task<int> GetUnreadCountAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        return await _repository.GetUnreadCountAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
    }

    public async Task MarkReadAsync(Guid gameId, Guid itemId, CancellationToken ct = default)
        => await _repository.MarkReadAsync(gameId, itemId, ct).ConfigureAwait(false);

    public async Task MarkAllReadAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        await _repository.MarkAllReadAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
    }

    public async Task AddItemAsync(Guid gameId, int teamId, string title, string body, string severity,
        string? deepLinkSegment = null, CancellationToken ct = default)
    {
        var domainSeverity = severity switch
        {
            "Error" => InboxSeverity.Error,
            "Warning" => InboxSeverity.Warning,
            _ => InboxSeverity.Info
        };

        var message = new InboxMessage(Guid.NewGuid(), teamId, title, body, domainSeverity,
            DateTime.UtcNow, deepLinkSegment);

        await _repository.AddAsync(gameId, message, ct).ConfigureAwait(false);
    }

    private static InboxItemVm MapToVm(InboxMessage m) =>
        new(m.Id,
            m.Title,
            m.Body,
            m.Severity switch
            {
                InboxSeverity.Error => "Error",
                InboxSeverity.Warning => "Warning",
                _ => "Info"
            },
            m.Severity switch
            {
                InboxSeverity.Error => "Urgent",
                InboxSeverity.Warning => "Important",
                _ => "Info"
            },
            m.DeepLinkSegment,
            FormatRelativeTime(m.CreatedAt),
            m.IsRead);

    private static string FormatRelativeTime(DateTime dt)
    {
        var diff = DateTime.UtcNow - dt;
        if (diff.TotalMinutes < 1) return "just now";
        if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes}m ago";
        if (diff.TotalHours < 24) return $"{(int)diff.TotalHours}h ago";
        if (diff.TotalDays < 7) return $"{(int)diff.TotalDays}d ago";
        return dt.ToString("MMM d");
    }
}
