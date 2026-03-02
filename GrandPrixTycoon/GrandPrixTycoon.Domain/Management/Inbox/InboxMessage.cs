namespace GrandPrixTycoon.Domain.Management.Inbox;

public sealed class InboxMessage
{
    public Guid Id { get; private set; }
    public int TeamId { get; private set; }
    public string Title { get; private set; }
    public string Body { get; private set; }
    public InboxSeverity Severity { get; private set; }
    public string? DeepLinkSegment { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public bool IsRead { get; private set; }

    public InboxMessage(
        Guid id,
        int teamId,
        string title,
        string body,
        InboxSeverity severity,
        DateTime createdAt,
        string? deepLinkSegment = null)
    {
        Id = id;
        TeamId = teamId;
        Title = title;
        Body = body;
        Severity = severity;
        CreatedAt = createdAt;
        DeepLinkSegment = deepLinkSegment;
        IsRead = false;
    }

    public void MarkRead() => IsRead = true;
}
