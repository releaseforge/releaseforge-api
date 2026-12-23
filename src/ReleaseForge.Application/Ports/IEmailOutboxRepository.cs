using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Ports;

/// <summary>
/// The transactional outbox. Rows are added inside the same <see cref="IUnitOfWork"/> save as
/// the change they report; a separate worker sends them.
/// </summary>
public interface IEmailOutboxRepository
{
    void Add(EmailOutboxMessage message);

    /// <summary>Pending mails of one tracker, used to redirect or cancel the reminder.</summary>
    Task<List<EmailOutboxMessage>> GetPendingForTrackerAsync(
        Guid trackerId,
        CancellationToken cancellationToken = default);
}
