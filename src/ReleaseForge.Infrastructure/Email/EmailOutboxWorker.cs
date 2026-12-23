using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Enums;
using ReleaseForge.Infrastructure.Persistence;

namespace ReleaseForge.Infrastructure.Email;

/// <summary>
/// Drains the outbox. Every row is sent under a <c>FOR UPDATE SKIP LOCKED</c> lock, so two
/// API instances can run this worker side by side without ever sending a mail twice, and a
/// failure is retried with backoff instead of failing the request that queued it.
/// <para>
/// Delivery is at-least-once: a crash after SMTP accepts a mail but before the row is marked
/// Sent sends it again on the next tick. Each row carries a Message-ID generated once when
/// it was queued, so retries reuse the same Message-ID and mail clients can deduplicate.
/// </para>
/// <para>
/// Thread mails of a tracker are strictly ordered. A row is only claimable when no earlier
/// thread row (lower OrderKey) of the same tracker is still Pending, including rows waiting
/// in retry backoff; reminders are outside the thread and are claimed independently.
/// </para>
/// <para>
/// A thread row reaches Failed after five failed attempts. Failed rows are not Pending, so
/// they no longer block the thread: the next Pending row becomes the head and is sent on the
/// next tick (one bad update does not stall the deployment's later updates forever).
/// </para>
/// </summary>
internal sealed class EmailOutboxWorker(
    IServiceScopeFactory scopeFactory,
    SmtpSettings smtp,
    ILogger<EmailOutboxWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);

    /// <summary>How many pending rows are considered per tick.</summary>
    private const int CandidateBatch = 50;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        try
        {
            do
            {
                await ProcessAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }

    private async Task ProcessAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();

            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();

            var now = DateTime.UtcNow;
            var candidates = await LoadCandidatesAsync(context, now, cancellationToken);

            if (candidates.Count == 0)
                return;

            // Reminders are outside the thread; thread mails go strictly in OrderKey order.
            var sendable = EmailOutboxOrdering.SelectSendable(candidates, now);

            foreach (var candidate in sendable)
            {
                if (cancellationToken.IsCancellationRequested)
                    return;

                await SendOneAsync(context, sender, candidate.Id, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // A bad tick must never stop the worker; the next tick retries.
            logger.LogError(exception, "The email outbox worker failed.");
        }
    }

    /// <summary>
    /// Loads the due rows that are at the head of their queue: the lowest OrderKey per
    /// tracker among thread mails, plus any due reminder. A tracker whose head row is in
    /// retry backoff has a head row that is not due, so its later rows are not candidates.
    /// Only Pending rows are ranked, so a Sent or Failed head does not block the next row.
    /// </summary>
    internal static async Task<List<PendingEmailRow>> LoadCandidatesAsync(
        AppDbContext context,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var connection = context.Database.GetDbConnection();

        if (connection.State != ConnectionState.Open)
            await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT "Id", "DeploymentTrackerId", "Kind", "OrderKey", "NextAttemptAtUtc"
            FROM (
                SELECT
                    e."Id", e."DeploymentTrackerId", e."Kind", e."OrderKey", e."NextAttemptAtUtc",
                    ROW_NUMBER() OVER (
                        PARTITION BY
                            CASE WHEN e."Kind" IN ('Started', 'Update', 'Closed')
                                 THEN e."DeploymentTrackerId" END,
                            CASE WHEN e."Kind" NOT IN ('Started', 'Update', 'Closed')
                                 THEN e."Id" END
                        ORDER BY e."OrderKey", e."Id") AS head_rank
                FROM email_outbox e
                WHERE e."Status" = 'Pending'
            ) ranked
            WHERE head_rank = 1 AND "NextAttemptAtUtc" <= @now
            ORDER BY "NextAttemptAtUtc"
            LIMIT @limit
            """;

        AddParameter(command, "now", nowUtc);
        AddParameter(command, "limit", CandidateBatch);

        var rows = new List<PendingEmailRow>();

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new PendingEmailRow(
                reader.GetGuid(0),
                reader.IsDBNull(1) ? null : reader.GetGuid(1),
                Enum.Parse<EmailOutboxKind>(reader.GetString(2)),
                reader.GetInt32(3),
                reader.GetDateTime(4)));
        }

        return rows;
    }

    private async Task SendOneAsync(
        AppDbContext context,
        IEmailSender sender,
        Guid messageId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var now = DateTime.UtcNow;

            if (!await TryLockAsync(context, transaction, messageId, now, cancellationToken))
            {
                // Another instance owns the row, or it is no longer pending.
                await transaction.RollbackAsync(cancellationToken);
                return;
            }

            var message = await context.EmailOutbox
                .FirstOrDefaultAsync(row => row.Id == messageId, cancellationToken);

            if (message is null || message.Status != EmailOutboxStatus.Pending)
            {
                await transaction.RollbackAsync(cancellationToken);
                return;
            }

            var outgoing = new OutgoingEmail(
                smtp.FromAddress,
                smtp.FromName,
                EmailAddressList.Split(message.ToEmails),
                EmailAddressList.Split(message.CcEmails),
                message.Subject,
                message.HtmlBody,
                message.MessageId,
                message.InReplyTo,
                message.References,
                message.GetInlineImages()
                    .Select(image => new OutgoingEmailInlineImage(
                        image.ContentId,
                        image.ContentType,
                        image.FileName,
                        image.Content))
                    .ToList());

            try
            {
                await sender.SendAsync(outgoing, cancellationToken);

                message.MarkSent(now);

                logger.LogInformation(
                    "Sent {Kind} mail {MessageId} of deployment {TrackerId}.",
                    message.Kind,
                    message.MessageId,
                    message.DeploymentTrackerId?.ToString() ?? "-");
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                message.RegisterFailure(exception.Message, now);

                if (message.Status == EmailOutboxStatus.Failed)
                {
                    // The row is parked for good; the next Pending mail of this tracker is
                    // unblocked because failed rows no longer count as an earlier pending row.
                    logger.LogWarning(
                        exception,
                        "Giving up on {Kind} mail {MessageId} of deployment {TrackerId} update seq {Seq} after {Attempts} attempts; later mails in the thread are unblocked.",
                        message.Kind,
                        message.MessageId,
                        message.DeploymentTrackerId?.ToString() ?? "-",
                        message.UpdateSeq?.ToString() ?? "-",
                        message.Attempts);
                }
                else
                {
                    logger.LogError(
                        exception,
                        "Sending {Kind} mail {MessageId} failed; attempt {Attempts}, status {Status}.",
                        message.Kind,
                        message.MessageId,
                        message.Attempts,
                        message.Status);
                }
            }

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>
    /// Locks the row without waiting for another instance to release it, and re-checks under
    /// the lock that it is still due and still the head of its tracker's thread. This repeats
    /// the candidate rule atomically, so a row that stopped being the head between the
    /// candidate query and the lock is skipped instead of sent out of order.
    /// </summary>
    internal static async Task<bool> TryLockAsync(
        AppDbContext context,
        IDbContextTransaction transaction,
        Guid messageId,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var connection = context.Database.GetDbConnection();

        if (connection.State != ConnectionState.Open)
            await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = """
            SELECT e."Id"
            FROM email_outbox e
            WHERE e."Id" = @id
              AND e."Status" = 'Pending'
              AND e."NextAttemptAtUtc" <= @now
              AND (
                  e."Kind" NOT IN ('Started', 'Update', 'Closed')
                  OR e."DeploymentTrackerId" IS NULL
                  OR NOT EXISTS (
                      SELECT 1
                      FROM email_outbox earlier
                      WHERE earlier."DeploymentTrackerId" = e."DeploymentTrackerId"
                        AND earlier."Status" = 'Pending'
                        AND earlier."Kind" IN ('Started', 'Update', 'Closed')
                        AND (earlier."OrderKey" < e."OrderKey"
                             OR (earlier."OrderKey" = e."OrderKey" AND earlier."Id" < e."Id"))))
            FOR UPDATE SKIP LOCKED
            """;

        AddParameter(command, "id", messageId);
        AddParameter(command, "now", nowUtc);

        var result = await command.ExecuteScalarAsync(cancellationToken);

        return result is not null && result is not DBNull;
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
