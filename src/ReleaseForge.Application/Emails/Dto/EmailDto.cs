using MediatR;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Emails.Dto;

public sealed record EmailDto(
    Guid Id,
    string Kind,
    Guid? ProductId,
    Guid? RequestId,
    IReadOnlyList<string> To,
    IReadOnlyList<string> Cc,
    string Subject,
    string Html,
    string Text,
    DateTime CreatedAt);

internal static class EmailDtoFactory
{
    public static EmailDto From(EmailMessage email) => new(
        email.Id,
        email.Kind,
        email.ProductId,
        email.RequestId,
        email.To,
        email.Cc,
        email.Subject,
        email.Html,
        email.Text,
        email.CreatedAt);
}
