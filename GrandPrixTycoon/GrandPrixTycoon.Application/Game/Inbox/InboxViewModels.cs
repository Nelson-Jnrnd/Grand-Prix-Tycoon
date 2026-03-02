namespace GrandPrixTycoon.Application.Game.Inbox;

public sealed record InboxIndexVm(
    IReadOnlyList<InboxItemVm> Items,
    int UnreadCount);

public sealed record InboxItemVm(
    Guid Id,
    string Title,
    string Body,
    string Severity,
    string SeverityDisplay,
    string? DeepLinkSegment,
    string CreatedAtDisplay,
    bool IsRead);
