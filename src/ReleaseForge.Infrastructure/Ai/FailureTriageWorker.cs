using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReleaseForge.Application.Deployments.Triage;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Infrastructure.Ai;

/// <summary>Completes pending failure triages outside the HTTP request.</summary>
internal sealed class FailureTriageWorker(
    FailureTriageQueue queue,
    IServiceScopeFactory scopeFactory,
    TriagePromptProvider prompts,
    IOptions<AiSettings> settings,
    ILogger<FailureTriageWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var insightId in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ProcessAsync(insightId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failure triage {InsightId} did not complete.", insightId);
            }
        }
    }

    private async Task ProcessAsync(Guid insightId, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();

        var insights = scope.ServiceProvider.GetRequiredService<IAiInsightRepository>();
        var deployments = scope.ServiceProvider.GetRequiredService<IDeploymentRepository>();
        var services = scope.ServiceProvider.GetRequiredService<IServiceRepository>();
        var environments = scope.ServiceProvider.GetRequiredService<IEnvironmentRepository>();
        var runner = scope.ServiceProvider.GetRequiredService<FailureTriageRunner>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var insight = await insights.GetByIdAsync(insightId, cancellationToken);
        if (insight is null || insight.Status != AiInsightStatus.Pending)
            return;

        var model = settings.Value.Model;

        var deployment = await deployments.GetByIdAsync(insight.EntityId, cancellationToken);
        if (deployment is null)
        {
            await FailAsync(insight, "The deployment no longer exists.", model, insights, unitOfWork, cancellationToken);
            return;
        }

        var service = await services.GetByIdAsync(deployment.ServiceId, cancellationToken);
        if (service is null)
        {
            await FailAsync(insight, "The service of this deployment no longer exists.", model, insights, unitOfWork, cancellationToken);
            return;
        }

        var environment = await environments.GetByIdAsync(service.ProductId, deployment.EnvironmentId, cancellationToken);
        if (environment is null)
        {
            await FailAsync(insight, "The environment of this deployment no longer exists.", model, insights, unitOfWork, cancellationToken);
            return;
        }

        if (string.IsNullOrWhiteSpace(deployment.LogText))
        {
            await FailAsync(insight, "No deployment log is stored for this deployment.", model, insights, unitOfWork, cancellationToken);
            return;
        }

        var logLines = LogPreparation.PrepareLines(deployment.LogText);
        var log = string.Join("\n", logLines);

        var previous = await deployments.GetLatestSucceededAsync(
            service.Id, deployment.EnvironmentId, cancellationToken);

        var userPrompt = TriagePrompt.BuildUserPrompt(
            service.Name,
            service.Kind.ToString(),
            environment.Name,
            deployment.Version,
            previous?.Version ?? "none",
            commits: null,
            log,
            logLines.Count);

        var result = await runner.RunAsync(prompts.SystemPrompt, userPrompt, log, cancellationToken);

        if (result.Answer is null)
            insight.MarkFailed(result.Error ?? "The failure triage did not return an answer.", model);
        else
            insight.MarkReady(result.Answer.ToJson(), model);

        insights.Update(insight);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static async Task FailAsync(
        AiInsight insight,
        string error,
        string model,
        IAiInsightRepository insights,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        insight.MarkFailed(error, model);
        insights.Update(insight);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
