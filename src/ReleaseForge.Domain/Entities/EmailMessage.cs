namespace ReleaseForge.Domain.Entities;

/// <summary>An outbox email persisted by the API.</summary>
public class EmailMessage
{
    public Guid Id { get; private set; }
    public string Kind { get; private set; } = string.Empty;
    public Guid? ProductId { get; private set; }
    public Guid? RequestId { get; private set; }
    public List<string> To { get; private set; } = [];
    public List<string> Cc { get; private set; } = [];
    public string Subject { get; private set; } = string.Empty;
    public string Html { get; private set; } = string.Empty;
    public string Text { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }

    private EmailMessage() { }

    public EmailMessage(
        string kind,
        Guid? productId,
        Guid? requestId,
        List<string> to,
        List<string> cc,
        string subject,
        string html,
        string text)
    {
        Id = Guid.NewGuid();
        Kind = kind;
        ProductId = productId;
        RequestId = requestId;
        To = to;
        Cc = cc;
        Subject = subject;
        Html = html;
        Text = text;
        CreatedAt = DateTime.UtcNow;
    }
}
