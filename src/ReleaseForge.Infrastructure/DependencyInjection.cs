using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ReleaseForge.Application.DeploymentTrackers.Attachments;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Deployments.Triage;
using ReleaseForge.Application.Ports;
using ReleaseForge.Infrastructure.Ai;
using ReleaseForge.Infrastructure.Email;
using ReleaseForge.Infrastructure.Identity;
using ReleaseForge.Infrastructure.Persistence;
using ReleaseForge.Infrastructure.Persistence.Repositories;
using ReleaseForge.Infrastructure.Security;
using ReleaseForge.Infrastructure.Storage;

namespace ReleaseForge.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection")));

        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
        {
            options.Password.RequireDigit = true;
            options.Password.RequiredLength = 8;
            options.Password.RequireNonAlphanumeric = false;
            options.User.RequireUniqueEmail = true;

            // Schema version 3 adds the AspNetUserPasskeys table. Passkey storage needs it.
            options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
        })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<ContentBackfillService>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IServiceRepository, ServiceRepository>();
        services.AddScoped<IReleaseRepository, ReleaseRepository>();
        services.AddScoped<IDeploymentRepository, DeploymentRepository>();
        services.AddScoped<IEnvironmentRepository, EnvironmentRepository>();
        services.AddScoped<IPipelineRepository, PipelineRepository>();
        services.AddScoped<IAiInsightRepository, AiInsightRepository>();
        services.AddScoped<IDeploymentRequestRepository, DeploymentRequestRepository>();
        services.AddScoped<IEmailRepository, EmailRepository>();
        services.AddScoped<ReleaseForge.Application.Emails.ServerEmailQueue>();
        services.AddScoped<IDeploymentTrackerRepository, DeploymentTrackerRepository>();
        services.AddScoped<IAttachmentStorage, DbAttachmentStorage>();
        services.AddSingleton<IHtmlSanitizer, HtmlSanitizerService>();
        services.AddSingleton(ReadAttachmentSettings(configuration));

        // Mail: one builder shared by the handlers and the preview endpoint, one transport
        // used only by the worker.
        services.AddSingleton(SmtpSettings.Read(configuration));
        services.AddSingleton(EmailConfiguration.ReadSettings(configuration));
        services.AddSingleton(EmailConfiguration.ReadDefaults(configuration));
        services.AddSingleton<DeploymentEmailBuilder>();
        services.AddSingleton<ReleaseForge.Application.DeploymentRequests.Emails.DeploymentRequestEmailBuilder>();
        services.AddSingleton<ReleaseForge.Application.Emails.TeamAssignmentEmailBuilder>();
        services.AddScoped<IUserDirectory, UserDirectory>();
        services.AddScoped<IEmailOutboxRepository, EmailOutboxRepository>();
        services.AddScoped<IEmailSender, SmtpEmailSender>();

        services.Configure<AiSettings>(configuration.GetSection(AiSettings.SectionName));

        var aiSettings = configuration.GetSection(AiSettings.SectionName).Get<AiSettings>() ?? new AiSettings();

        services.AddHttpClient<IAiClient, OllamaAiClient>(client =>
        {
            client.BaseAddress = new Uri($"{aiSettings.BaseUrl.TrimEnd('/')}/", UriKind.Absolute);
            client.Timeout = TimeSpan.FromSeconds(
                aiSettings.TimeoutSeconds > 0 ? aiSettings.TimeoutSeconds : 180);
        });

        services.AddSingleton<FailureTriageQueue>();
        services.AddSingleton<IFailureTriageQueue>(provider => provider.GetRequiredService<FailureTriageQueue>());
        services.AddSingleton<TriagePromptProvider>();
        services.AddScoped<FailureTriageRunner>();
        services.AddHostedService<FailureTriageWorker>();
        services.AddHostedService<AttachmentRetentionWorker>();
        services.AddHostedService<EmailOutboxWorker>();

        return services;
    }

    /// <summary>Reads the attachment limits and keeps them inside what the endpoint accepts.</summary>
    private static TrackerAttachmentSettings ReadAttachmentSettings(IConfiguration configuration)
    {
        const long oneMegabyte = 1024 * 1024;

        var maxFileSize = configuration.GetValue<long?>("DeploymentTracker:Attachments:MaxFileSizeBytes")
            ?? TrackerAttachmentSettings.DefaultMaxFileSizeBytes;

        var maxFiles = configuration.GetValue<int?>("DeploymentTracker:Attachments:MaxFilesPerUpdate")
            ?? TrackerAttachmentSettings.DefaultMaxFilesPerUpdate;

        return new TrackerAttachmentSettings(
            Math.Clamp(maxFileSize, oneMegabyte, 20 * oneMegabyte),
            Math.Clamp(maxFiles, 1, 10));
    }
}
