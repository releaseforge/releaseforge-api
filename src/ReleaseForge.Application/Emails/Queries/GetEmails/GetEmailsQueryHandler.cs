using MediatR;
using ReleaseForge.Application.Emails.Dto;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.Emails.Queries.GetEmails;

internal sealed class GetEmailsQueryHandler(
    IEmailRepository emailRepository) : IRequestHandler<GetEmailsQuery, List<EmailDto>>
{
    public async Task<List<EmailDto>> Handle(GetEmailsQuery request, CancellationToken cancellationToken)
    {
        var emails = await emailRepository.GetAllAsync(request.ProductId, cancellationToken);
        return emails.Select(EmailDtoFactory.From).ToList();
    }
}
