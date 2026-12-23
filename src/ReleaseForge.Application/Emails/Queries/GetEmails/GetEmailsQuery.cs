using MediatR;
using ReleaseForge.Application.Emails.Dto;

namespace ReleaseForge.Application.Emails.Queries.GetEmails;

public sealed record GetEmailsQuery(Guid? ProductId = null) : IRequest<List<EmailDto>>;
