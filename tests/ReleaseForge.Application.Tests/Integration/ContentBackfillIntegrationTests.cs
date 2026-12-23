using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;
using ReleaseForge.Infrastructure.Persistence;
using ReleaseForge.Infrastructure.Security;

namespace ReleaseForge.Application.Tests.Integration;

[Collection(PostgresCollection.Name)]
public class ContentBackfillIntegrationTests(PostgresFixture fixture)
{
    [Fact]
    public async Task Backfill_CleansLegacyRows_AndASecondRunChangesNothing()
    {
        var product = new Product("Backfill Product", null);
        var environment = product.CreateEnvironment("Production");
        var service = product.CreateService(
            "backfill-api",
            ServiceKind.Api,
            description: null,
            repositoryUrl: null,
            defaultBranch: null,
            path: null,
            devOpsOwnerId: null);
        var release = product.CreateRelease("1.0.0", "Backfill release", null);
        release.AddItem(service.Id, "1.0.0");

        Guid requestId;
        Guid deploymentId;
        Guid trackerId;
        Guid readyInsightId;
        Guid failedInsightId;

        await using (var seed = new AppDbContext(fixture.Options))
        {
            await seed.Database.ExecuteSqlRawAsync("DELETE FROM content_backfill_markers");
            seed.Products.Add(product);
            await seed.SaveChangesAsync();

            var request = new DeploymentRequest(
                product.Id,
                release.Id,
                environment.Id,
                [service.Id],
                "Application",
                [],
                [],
                [],
                "<p onclick=\"steal()\">Legacy notes</p><script>alert(1)</script>",
                null,
                [],
                [],
                Guid.NewGuid(),
                null);

            var deployment = new Deployment(service.Id, release.Id, environment.Id, "1.0.0");

            var tracker = new DeploymentTracker(
                "Backfill tracker",
                null,
                "Production",
                DateTime.UtcNow.AddMinutes(5),
                Guid.NewGuid(),
                [("recipient@example.com", DeploymentRecipientType.To)]);
            tracker.Start();

            var update = tracker.AddUpdate(
                1,
                DateTime.UtcNow,
                "Raj Patel",
                Guid.NewGuid(),
                DeploymentUpdateAuthorRole.DevOps,
                component: null,
                DeploymentUpdateStatus.InProgress,
                "Legacy update",
                "<p onmouseover=\"x()\">Old details</p><script>evil()</script>",
                notes: null);

            update.Edit(
                "Edited update",
                "<p onclick=\"y()\">Current details</p><script>bad()</script>",
                notes: null,
                Guid.NewGuid());

            var readyInsight = new AiInsight("Deployment", deployment.Id, "failure_triage", 1);
            readyInsight.MarkReady(
                """{"summary":"token ghp_abcdefghijklmnopqrstuvwxyz0123456789 leaked","root_cause":"password=topsecret"}""",
                "qwen2.5");
            var failedInsight = new AiInsight("Deployment", deployment.Id, "failure_triage", 1);
            failedInsight.MarkFailed("Ollama error: Authorization: Basic dXNlcjpwYXNz", "qwen2.5");

            seed.AiInsights.Add(readyInsight);
            seed.AiInsights.Add(failedInsight);
            seed.DeploymentRequests.Add(request);
            seed.Deployments.Add(deployment);
            seed.DeploymentTrackers.Add(tracker);
            await seed.SaveChangesAsync();

            // SetLog already redacts, so write the legacy shape straight to the column to
            // simulate a row stored before the redactor existed.
            await seed.Database.ExecuteSqlInterpolatedAsync(
                $"""UPDATE deployments SET "LogText" = {"deploy line password=topsecret"} WHERE "Id" = {deployment.Id}""");

            requestId = request.Id;
            deploymentId = deployment.Id;
            trackerId = tracker.Id;
            readyInsightId = readyInsight.Id;
            failedInsightId = failedInsight.Id;
        }

        var first = await RunBackfillAsync();
        Assert.True(first.DeploymentsRedacted >= 1);
        Assert.True(first.RequestsSanitized >= 1);
        Assert.True(first.UpdatesSanitized >= 1);
        Assert.True(first.UpdateVersionsSanitized >= 1);
        Assert.True(first.AiInsightsRedacted >= 2);

        var afterFirst = await ReadAsync(requestId, deploymentId, trackerId);
        Assert.DoesNotContain("topsecret", afterFirst.LogText);
        Assert.Contains("password=***", afterFirst.LogText);

        Assert.DoesNotContain("<script", afterFirst.NotesHtml);
        Assert.DoesNotContain("onclick", afterFirst.NotesHtml);
        Assert.Contains("Legacy notes", afterFirst.NotesHtml);

        Assert.DoesNotContain("<script", afterFirst.UpdateDetailsHtml);
        Assert.DoesNotContain("onclick", afterFirst.UpdateDetailsHtml);
        Assert.Contains("Current details", afterFirst.UpdateDetailsHtml);

        Assert.DoesNotContain("<script", afterFirst.VersionDetailsHtml);
        Assert.DoesNotContain("onmouseover", afterFirst.VersionDetailsHtml);
        Assert.Contains("Old details", afterFirst.VersionDetailsHtml);

        var storedReady = await ReadInsightAsync(readyInsightId);
        var storedFailed = await ReadInsightAsync(failedInsightId);
        Assert.DoesNotContain("ghp_", storedReady.PayloadJson);
        Assert.DoesNotContain("topsecret", storedReady.PayloadJson);
        Assert.Contains("***", storedReady.PayloadJson);
        Assert.DoesNotContain("dXNlcjpwYXNz", storedFailed.Error);
        Assert.Contains("***", storedFailed.Error);

        var second = await RunBackfillAsync();
        Assert.Equal(0, second.TotalChanged);
        Assert.True(second.AlreadyCompleted);

        var afterSecond = await ReadAsync(requestId, deploymentId, trackerId);
        Assert.Equal(afterFirst.LogText, afterSecond.LogText);
        Assert.Equal(afterFirst.NotesHtml, afterSecond.NotesHtml);
        Assert.Equal(afterFirst.UpdateDetailsHtml, afterSecond.UpdateDetailsHtml);
        Assert.Equal(afterFirst.VersionDetailsHtml, afterSecond.VersionDetailsHtml);
        Assert.Equal(storedReady.PayloadJson, (await ReadInsightAsync(readyInsightId)).PayloadJson);
        Assert.Equal(storedFailed.Error, (await ReadInsightAsync(failedInsightId)).Error);
    }

    private async Task<(string PayloadJson, string? Error)> ReadInsightAsync(Guid insightId)
    {
        await using var context = new AppDbContext(fixture.Options);
        return await context.AiInsights
            .Where(insight => insight.Id == insightId)
            .Select(insight => new ValueTuple<string, string?>(insight.PayloadJson, insight.Error))
            .SingleAsync();
    }

    private async Task<ContentBackfillResult> RunBackfillAsync()
    {
        await using var context = new AppDbContext(fixture.Options);
        var service = new ContentBackfillService(
            context,
            new HtmlSanitizerService(),
            NullLogger<ContentBackfillService>.Instance);

        return await service.RunAsync();
    }

    private async Task<(string? LogText, string NotesHtml, string? UpdateDetailsHtml, string? VersionDetailsHtml)>
        ReadAsync(Guid requestId, Guid deploymentId, Guid trackerId)
    {
        await using var context = new AppDbContext(fixture.Options);

        var logText = await context.Deployments
            .Where(deployment => deployment.Id == deploymentId)
            .Select(deployment => deployment.LogText)
            .SingleAsync();

        var notesHtml = await context.DeploymentRequests
            .Where(request => request.Id == requestId)
            .Select(request => request.NotesHtml)
            .SingleAsync();

        var updateDetails = await context.DeploymentTrackerUpdates
            .Where(update => update.DeploymentId == trackerId)
            .Select(update => update.DetailsHtml)
            .SingleAsync();

        var versionDetails = await context.DeploymentTrackerUpdateVersions
            .Where(version => version.UpdateId ==
                context.DeploymentTrackerUpdates
                    .Where(update => update.DeploymentId == trackerId)
                    .Select(update => update.Id)
                    .Single())
            .Select(version => version.DetailsHtmlOld)
            .SingleAsync();

        return (logText, notesHtml, updateDetails, versionDetails);
    }
}
