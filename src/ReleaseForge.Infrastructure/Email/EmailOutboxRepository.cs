using Microsoft.EntityFrameworkCore;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;
using ReleaseForge.Infrastructure.Persistence;

namespace ReleaseForge.Infrastructure.Email;

internal sealed class EmailOutboxRepository(AppDbContext context) : IEmailOutboxRepository
{
    public void Add(EmailOutboxMessage message) => context.EmailOutbox.Add(message);

    public async Task<List<EmailOutboxMessage>> GetPendingForTrackerAsync(
        Guid trackerId,
        CancellationToken cancellationToken = default)
    {
        return await context.EmailOutbox
            .Where(message => message.DeploymentTrackerId == trackerId &&
                              message.Status == EmailOutboxStatus.Pending)
            .ToListAsync(cancellationToken);
    }
}
