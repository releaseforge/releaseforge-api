using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using MediatR;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Assistant;

/// <summary>
/// Answers questions about every ReleaseForge feature with the local Ollama model. A
/// snapshot of products, services, releases, deployments, requests, trackers and users
/// is placed in the system prompt, along with a short guide to how the app works.
/// Mail outbox rows, recipient addresses, attachment names and user email addresses are
/// deliberately left out: the assistant has no per-product access check, so its context
/// only carries data every signed-in role can already read on the dashboard.
/// </summary>
internal sealed class AskAssistantQueryHandler(
    IProductRepository products,
    IServiceRepository services,
    IReleaseRepository releases,
    IDeploymentRepository deployments,
    IDeploymentRequestRepository deploymentRequests,
    IDeploymentTrackerRepository trackers,
    IUserDirectory users,
    IAiClient aiClient) : IRequestHandler<AskAssistantQuery, AssistantAnswerDto>
{
    private const int MaxTrackers = 15;

    private const string FeatureGuide =
        "How ReleaseForge works:\n" +
        "- Roles: Admin (all rights), ReleaseManager (products, services, environments, pipelines, releases, trackers, approvals), " +
        "Developer (deployments, requests, tracker updates), DevOps (trackers, tracker updates, remove recipients), " +
        "QA (tracker updates), Viewer (read-only). New accounts get Viewer.\n" +
        "- Products own services, environments and releases. A service is one deployable unit with a repository, branch and pipelines. " +
        "Environments are shared by one product and ordered by sort order.\n" +
        "- Releases bundle service versions. Status flow: Draft -> Planned -> InProgress -> Deployed. A release can also be RolledBack or Cancelled.\n" +
        "- Deployments move one service version to one environment. Status flow: Pending -> InProgress -> Succeeded or Failed. " +
        "A deployment can be Cancelled, or RolledBack after it succeeded. A failed deployment keeps its pipeline log. " +
        "\"Explain failure\" asks local AI for a probable cause, evidence and suggested action. Triage is advice only.\n" +
        "- Deployment requests ask to deploy selected services of a release to one environment. Status: PendingApproval -> Approved or Rejected. " +
        "Approval creates one pending deployment per selected service. The navbar shows the pending approval count.\n" +
        "- Deployment trackers give a status page and one email thread for a scheduled deployment. " +
        "Status flow: Scheduled -> Running -> Closed (Success, Failed, RolledBack). Rescheduling moves the tracker. " +
        "A reminder email is queued 10 minutes before the scheduled time. Updates have author, time, component, status, summary, " +
        "details, notes and attachments (default limits: 5 files, 5 MB per file). Recipients are To or Cc; changing them redirects pending mails. " +
        "Thread emails use the subject \"Deployment: <name>\"; later mails reply to the first mail. Editing an update sends mail only when EmailOnEdit is true.\n" +
        "- Email outbox: use cases write mail rows in the same database transaction as the change. A background worker polls every 15 seconds " +
        "and sends the rows over SMTP. Tracker mails go to the tracker To and Cc recipients. Recipients read the mails in their email client. " +
        "When Smtp:Enabled=false, the API only logs the mail and does not send it. Failed sends retry after 1, 5, 15 and 60 minutes; " +
        "after 5 failed tries the row is marked Failed.\n" +
        "- The \"Ask AI\" button on every page opens this assistant. It reads a database snapshot and cannot change data. " +
        "The Dashboard shows metrics, active deployments, recent activity and environment health. The Outbox page lists stored emails.";

    private const string AnswerRules =
        "Answer rules:\n" +
        "1. Use only facts from the snapshot and the guide above. Never invent names, counts, dates, versions or states. " +
        "Do not add outside knowledge about SMTP, databases or other tools. If the snapshot and guide do not state a fact, say you cannot confirm it.\n" +
        "2. If the snapshot has no data for the question, say so in one short sentence and name what is missing.\n" +
        "3. Quote exact names, versions, environments, statuses and dates from the snapshot. Times are UTC.\n" +
        "4. Use short plain sentences. Use lines that start with \"- \" for lists. Do not use markdown tables, headings, bold or code blocks.\n" +
        "5. For questions about how a feature works, explain the steps in 2 to 5 sentences using the guide.\n" +
        "6. For a failed deployment, explain the cause from its Failure log excerpt and quote the key error text.\n" +
        "7. Answer in the same language as the question.";

    private static readonly Regex MarkdownBold = new(@"\*\*|__", RegexOptions.Compiled);
    private static readonly Regex MarkdownInlineCode = new("`", RegexOptions.Compiled);
    private static readonly Regex MarkdownHeading = new(@"^\s{0,3}#{1,6}\s*", RegexOptions.Multiline | RegexOptions.Compiled);
    private static readonly Regex ManyBlankLines = new(@"\n{3,}", RegexOptions.Compiled);

    public async Task<AssistantAnswerDto> Handle(
        AskAssistantQuery request,
        CancellationToken cancellationToken)
    {
        var productList = await products.GetAllAsync(cancellationToken);
        var serviceList = new List<Service>();
        var releaseList = new List<Release>();

        foreach (var product in productList)
        {
            serviceList.AddRange(await services.GetByProductIdAsync(product.Id, cancellationToken));
            releaseList.AddRange(await releases.GetByProductIdAsync(product.Id, cancellationToken));
        }

        var deploymentList = await deployments.GetAllAsync(cancellationToken);
        var requestList = await deploymentRequests.GetAllAsync(null, cancellationToken);
        var userList = await users.GetAllAsync(cancellationToken);

        var trackerSummaries = await trackers.GetAllAsync(null, cancellationToken);
        var trackerDetails = new List<DeploymentTracker>();

        foreach (var summary in trackerSummaries.Take(MaxTrackers))
        {
            var detail = await trackers.GetDetailAsync(summary.Id, cancellationToken);
            trackerDetails.Add(detail ?? summary);
        }

        var context = AssistantContextBuilder.Build(
            DateTime.UtcNow,
            userList,
            productList,
            serviceList,
            releaseList,
            deploymentList,
            requestList,
            trackerDetails);

        var instructions =
            "You are the ReleaseForge assistant. You help users understand ReleaseForge data and features.\n\n" +
            FeatureGuide + "\n\n" +
            AnswerRules + "\n\n" +
            "ReleaseForge data snapshot (the only source of facts about the current data):\n" +
            context;

        var messages = new List<AiChatMessage>();

        if (request.History is not null)
        {
            foreach (var message in request.History
                .Where(message => message.Role is "user" or "assistant")
                .TakeLast(12))
            {
                var content = message.Content.Trim();
                if (content.Length == 0)
                    continue;

                messages.Add(new AiChatMessage(
                    message.Role,
                    content.Length > 2000 ? content[..2000] : content));
            }
        }

        messages.Add(new AiChatMessage("user", request.Question.Trim()));

        try
        {
            var answer = await aiClient.CompleteChatAsync(instructions, messages, cancellationToken);
            var cleaned = CleanAnswer(answer);

            return new AssistantAnswerDto(
                cleaned.Length == 0
                    ? "The assistant did not return an answer. Try a shorter question."
                    : cleaned);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return new AssistantAnswerDto(
                $"The local AI assistant could not answer. Check that Ollama is running. ({exception.Message})");
        }
    }

    /// <summary>Removes markdown marks the local model adds even when asked not to.</summary>
    internal static string CleanAnswer(string? answer)
    {
        if (string.IsNullOrWhiteSpace(answer))
            return string.Empty;

        var text = answer.Replace("\r\n", "\n");
        text = MarkdownHeading.Replace(text, string.Empty);
        text = MarkdownBold.Replace(text, string.Empty);
        text = MarkdownInlineCode.Replace(text, string.Empty);
        text = ManyBlankLines.Replace(text, "\n\n");

        return text.Trim();
    }
}

/// <summary>Builds a compact text snapshot of all ReleaseForge data for the model prompt.</summary>
internal static class AssistantContextBuilder
{
    private const int MaxContextLength = 16_000;
    private const int MaxDeployments = 40;
    private const int MaxRequests = 25;
    private const int MaxUpdatesPerTracker = 12;

    private static readonly Regex HtmlTag = new(@"<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex WhiteSpace = new(@"\s+", RegexOptions.Compiled);

    public static string Build(
        DateTime nowUtc,
        IReadOnlyList<DirectoryUser> users,
        IReadOnlyList<Product> products,
        IReadOnlyList<Service> services,
        IReadOnlyList<Release> releases,
        IReadOnlyList<Deployment> deployments,
        IReadOnlyList<DeploymentRequest> requests,
        IReadOnlyList<DeploymentTracker> trackers)
    {
        var productNames = products.ToDictionary(product => product.Id, product => product.Name);
        var serviceNames = services.ToDictionary(service => service.Id, service => service.Name);
        var releaseInfo = releases.ToDictionary(
            release => release.Id,
            release => $"{productNames.GetValueOrDefault(release.ProductId, "Unknown product")} release {release.Version} ({release.Title}, {release.Status})");
        var environmentNames = products
            .SelectMany(product => product.Environments)
            .GroupBy(environment => environment.Id)
            .ToDictionary(group => group.Key, group => group.First().Name);
        var userNames = users.ToDictionary(user => user.Id, user => user.Name);

        var text = new StringBuilder();

        text.AppendLine("Times are UTC. All collections are complete unless a limit is stated. \"none\" means no record exists.");
        text.AppendLine();

        var deploymentCounts = string.Join(", ", deployments
            .GroupBy(deployment => deployment.Status)
            .OrderBy(group => group.Key.ToString(), StringComparer.Ordinal)
            .Select(group => $"{group.Key}: {group.Count()}"));
        var requestCounts = string.Join(", ", requests
            .GroupBy(request => request.Status)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => $"{group.Key}: {group.Count()}"));
        var trackerCounts = string.Join(", ", trackers
            .GroupBy(tracker => tracker.Status)
            .OrderBy(group => group.Key.ToString(), StringComparer.Ordinal)
            .Select(group => $"{group.Key}: {group.Count()}"));
        var pendingRequests = requests.Count(request => request.Status == "PendingApproval");

        text.AppendLine("SUMMARY:");
        text.AppendLine($"- Products: {products.Count} | Services: {services.Count} | Environments: {environmentNames.Count} | Releases: {releases.Count}");
        text.AppendLine($"- Deployments: {deployments.Count} ({orNone(deploymentCounts)})");
        text.AppendLine($"- Deployment requests: {requests.Count} ({orNone(requestCounts)}) | Pending approval: {pendingRequests}");
        text.AppendLine($"- Deployment trackers (shown): {trackers.Count} ({orNone(trackerCounts)}) | Users: {users.Count}");
        text.AppendLine();

        text.AppendLine($"USERS ({users.Count}):");
        foreach (var user in users)
            text.AppendLine($"- {user.Name} role: {orNone(user.Role)}");
        text.AppendLine();

        text.AppendLine($"PRODUCTS ({products.Count}):");
        if (products.Count == 0)
            text.AppendLine("- none");
        foreach (var product in products)
        {
            text.AppendLine($"- {product.Name} (slug {product.Slug}) | description: {line(product.Description, 300) ?? "no description"} | DevOps owner: {OwnerName(product.DevOpsOwnerId, userNames)}");
            text.AppendLine($"  Created: {FormatTime(product.CreatedAt)} | Team: {orNone(string.Join(", ", product.Members.Select(member => $"{OwnerName(member.UserId, userNames)} ({member.Role})")))}");

            var productServices = services.Where(service => service.ProductId == product.Id).ToList();
            text.AppendLine("  Services: " + (productServices.Count == 0
                ? "none"
                : string.Join("; ", productServices.Select(service =>
                    $"{service.Name} ({service.Kind})" +
                    (string.IsNullOrWhiteSpace(service.RepositoryUrl) ? "" : $", repo {service.RepositoryUrl}") +
                    (string.IsNullOrWhiteSpace(service.DefaultBranch) ? "" : $", branch {service.DefaultBranch}") +
                    (string.IsNullOrWhiteSpace(service.Path) ? "" : $", path {service.Path}") +
                    $", DevOps owner: {OwnerName(service.DevOpsOwnerId, userNames)}" +
                    (service.Pipelines.Count == 0 ? "" : $", pipelines: {string.Join("/", service.Pipelines.Select(pipeline => pipeline.Name))}")))));

            var environments = product.Environments.OrderBy(environment => environment.SortOrder).ToList();
            text.AppendLine("  Environments: " + (environments.Count == 0
                ? "none"
                : string.Join(", ", environments.Select((environment, index) => $"{index + 1}. {environment.Name}"))));

            var productReleases = releases
                .Where(release => release.ProductId == product.Id)
                .OrderByDescending(release => release.CreatedAt)
                .ToList();
            text.AppendLine($"  Releases ({productReleases.Count}): " + (productReleases.Count == 0 ? "none" : string.Empty));
            foreach (var release in productReleases)
            {
                var items = release.Items.Select(item =>
                    $"{serviceNames.GetValueOrDefault(item.ServiceId, item.ServiceId.ToString())} {item.ServiceVersion}");
                text.AppendLine($"  - Release {release.Version} \"{release.Title}\" | status: {release.Status}" +
                    (string.IsNullOrWhiteSpace(release.Description) ? "" : $" | description: {line(release.Description, 300)}") +
                    $" | services: {orNone(string.Join(", ", items))}" +
                    $" | created: {FormatTime(release.CreatedAt)}" +
                    (release.ReleasedAt is { } releasedAt ? $" | released: {FormatTime(releasedAt)}" : ""));
            }
        }
        text.AppendLine();

        var orderedDeployments = deployments
            .OrderByDescending(deployment => deployment.CreatedAt)
            .ToList();
        text.AppendLine($"DEPLOYMENTS ({deployments.Count}, latest {Math.Min(deployments.Count, MaxDeployments)}):");
        if (orderedDeployments.Count == 0)
            text.AppendLine("- none");
        foreach (var deployment in orderedDeployments.Take(MaxDeployments))
        {
            var completed = deployment.CompletedAt is { } end ? FormatTime(end) : "not completed";
            text.AppendLine(
                $"- {FormatTime(deployment.CreatedAt)} UTC | {productNames.GetValueOrDefault(ServiceProduct(services, deployment.ServiceId), "Unknown product")} / " +
                $"{serviceNames.GetValueOrDefault(deployment.ServiceId, "Unknown service")} | version {deployment.Version} | " +
                $"environment: {environmentNames.GetValueOrDefault(deployment.EnvironmentId, "Unknown environment")} | " +
                $"status: {deployment.Status} | started: {FormatNullable(deployment.StartedAt)} | completed: {completed}" +
                (deployment.ReleaseId is { } releaseId && releaseInfo.TryGetValue(releaseId, out var releaseLabel)
                    ? $" | release: {releaseLabel}"
                    : " | release: none"));

            if (deployment.Status == DeploymentStatus.Failed)
            {
                var logExcerpt = LogExcerpt(deployment.LogText);
                if (logExcerpt.Length > 0)
                    text.AppendLine($"  Failure log excerpt: {logExcerpt}");
            }
        }
        text.AppendLine();

        var orderedRequests = requests
            .OrderByDescending(request => request.CreatedAt)
            .ToList();
        text.AppendLine($"DEPLOYMENT REQUESTS ({requests.Count}, latest {Math.Min(requests.Count, MaxRequests)}):");
        if (orderedRequests.Count == 0)
            text.AppendLine("- none");
        foreach (var request in orderedRequests.Take(MaxRequests))
        {
            var requestServices = request.ServiceIds
                .Select(id => serviceNames.GetValueOrDefault(id, id.ToString()))
                .ToList();
            var notes = line(PlainText(request.NotesHtml), 300);
            var decision = request.DecidedById is { } decidedById
                ? $"decided by: {OwnerName(decidedById, userNames)} at {FormatNullable(request.DecidedAt)}" +
                  (string.IsNullOrWhiteSpace(request.DecisionNote) ? "" : $", decision note: {line(request.DecisionNote, 200)}")
                : "not decided yet";

            text.AppendLine(
                $"- status: {request.Status} | requested: {FormatTime(request.CreatedAt)} UTC | " +
                $"{productNames.GetValueOrDefault(request.ProductId, "Unknown product")} | " +
                $"release: {releaseInfo.GetValueOrDefault(request.ReleaseId, request.ReleaseId.ToString())} | " +
                $"environment: {environmentNames.GetValueOrDefault(request.EnvironmentId, "Unknown environment")} | " +
                $"services: {orNone(string.Join(", ", requestServices))} | type: {request.DeploymentType} | " +
                $"technologies: {orNone(string.Join(", ", request.Technologies))} | requested by: {OwnerName(request.RequestedById, userNames)}" +
                (request.ScheduledAt is { } scheduledAt ? $" | scheduled: {FormatTime(scheduledAt)}" : " | scheduled: none") +
                (string.IsNullOrWhiteSpace(notes) ? "" : $" | notes: {notes}") +
                $" | {decision}");
        }
        text.AppendLine();

        text.AppendLine($"DEPLOYMENT TRACKERS ({trackers.Count}):");
        if (trackers.Count == 0)
            text.AppendLine("- none");
        foreach (var tracker in trackers)
        {
            text.AppendLine(
                $"- \"{tracker.Name}\" | environment: {tracker.Environment} | status: {tracker.Status} | " +
                $"scheduled: {FormatTime(tracker.ScheduledAtUtc)} UTC | " +
                $"started: {FormatNullable(tracker.StartedAtUtc)} | ended: {FormatNullable(tracker.EndedAtUtc)}" +
                (string.IsNullOrWhiteSpace(tracker.Description) ? "" : $" | description: {line(tracker.Description, 300)}"));
            text.AppendLine($"  Updates: {tracker.Updates.Count}" +
                (tracker.Updates.Count > MaxUpdatesPerTracker ? $" (showing latest {MaxUpdatesPerTracker})" : ""));

            foreach (var update in tracker.Updates.OrderBy(update => update.Seq).TakeLast(MaxUpdatesPerTracker))
            {
                var details = line(PlainText(update.DetailsHtml), 500) ?? string.Empty;

                text.AppendLine(
                    $"  - Update #{update.Seq} | {FormatTime(update.TimeUtc)} UTC | {update.UpdatedBy} ({update.UpdatedByRole}) | " +
                    $"component: {update.Component ?? "none"} | status: {update.Status} | summary: {line(update.Summary, 200) ?? "none"} | " +
                    $"edited: {((update.Version - 1) > 0 ? $"{update.Version - 1} times" : "no")}" +
                    (details.Length == 0 ? "" : $" | details: {details}") +
                    (string.IsNullOrWhiteSpace(update.Notes) ? "" : $" | notes: {line(update.Notes, 200)}"));
            }
        }

        var snapshot = text.ToString();

        return snapshot.Length <= MaxContextLength
            ? snapshot
            : snapshot[..MaxContextLength] + "\n[Snapshot cut at the size limit.]";
    }

    private static string orNone(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "none" : value;

    private static string? line(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var single = WhiteSpace.Replace(value, " ").Trim();
        return single.Length <= maxLength ? single : single[..maxLength] + "...";
    }

    private static readonly Regex ErrorLine = new(
        @"error|exception|fail|fatal|denied|timeout|refused",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RedactSecret = new(
        @"(?i)\b(password|pwd|secret|token|apikey|api_key)\s*=\s*[^;\s]+",
        RegexOptions.Compiled);

    private static string Shorten(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength] + "...";

    private static string LogExcerpt(string? logText)
    {
        if (string.IsNullOrWhiteSpace(logText))
            return string.Empty;

        var lines = logText
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        // The exception line gives the real cause. A second error line and the last
        // line give context. Skip stack frames and SQL fragments.
        var selected = new List<string>();
        var nonStackLines = lines.Where(line => !line.StartsWith("at ")).ToList();

        var exceptionLine = nonStackLines.FirstOrDefault(line =>
            line.Contains("exception", StringComparison.OrdinalIgnoreCase));
        if (exceptionLine is not null)
            selected.Add(Shorten(exceptionLine, 300));

        foreach (var line in nonStackLines.Where(line => ErrorLine.IsMatch(line)))
        {
            if (selected.Count >= 2)
                break;

            var shortLine = Shorten(line, 200);
            if (!selected.Contains(shortLine))
                selected.Add(shortLine);
        }

        if (nonStackLines.Count > 0)
        {
            var lastLine = Shorten(nonStackLines[^1], 160);
            if (!selected.Contains(lastLine))
                selected.Add(lastLine);
        }

        var excerpt = string.Join(" / ", selected);
        var single = WhiteSpace.Replace(excerpt, " ").Trim();
        single = RedactSecret.Replace(single, "$1=***");
        return single.Length <= 700 ? single : single[..700] + "...";
    }

    private static Guid ServiceProduct(IReadOnlyList<Service> services, Guid serviceId) =>
        services.FirstOrDefault(service => service.Id == serviceId)?.ProductId ?? Guid.Empty;

    private static string OwnerName(Guid? userId, IReadOnlyDictionary<Guid, string> userNames) =>
        userId is { } id && userNames.TryGetValue(id, out var name) ? name : "none";

    private static string PlainText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return string.Empty;

        var withoutTags = HtmlTag.Replace(html, " ");
        var decoded = WebUtility.HtmlDecode(withoutTags);
        return WhiteSpace.Replace(decoded, " ").Trim();
    }

    private static string FormatTime(DateTime value) =>
        value.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private static string FormatNullable(DateTime? value) =>
        value is { } time ? FormatTime(time) : "not yet";
}
