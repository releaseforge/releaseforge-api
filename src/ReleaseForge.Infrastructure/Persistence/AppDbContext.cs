using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Infrastructure.Identity;
using ReleaseForge.Infrastructure.Persistence.Configurations;

namespace ReleaseForge.Infrastructure.Persistence;

/// <summary>
/// The nine generic arguments are the overload that includes passkeys. The shorthand
/// <c>IdentityDbContext&lt;ApplicationUser&gt;</c> leaves the passkey entity out of the model.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole, string, IdentityUserClaim<string>,
        IdentityUserRole<string>, IdentityUserLogin<string>, IdentityRoleClaim<string>,
        IdentityUserToken<string>, IdentityUserPasskey<string>>(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<Release> Releases => Set<Release>();
    public DbSet<Deployment> Deployments => Set<Deployment>();
    public DbSet<DeploymentEnvironment> Environments => Set<DeploymentEnvironment>();
    public DbSet<Pipeline> Pipelines => Set<Pipeline>();
    public DbSet<AiInsight> AiInsights => Set<AiInsight>();
    public DbSet<DeploymentRequest> DeploymentRequests => Set<DeploymentRequest>();
    public DbSet<EmailMessage> Emails => Set<EmailMessage>();
    public DbSet<DeploymentTracker> DeploymentTrackers => Set<DeploymentTracker>();
    public DbSet<DeploymentTrackerRecipient> DeploymentTrackerRecipients => Set<DeploymentTrackerRecipient>();
    public DbSet<DeploymentTrackerUpdate> DeploymentTrackerUpdates => Set<DeploymentTrackerUpdate>();
    public DbSet<DeploymentTrackerUpdateVersion> DeploymentTrackerUpdateVersions => Set<DeploymentTrackerUpdateVersion>();
    public DbSet<DeploymentTrackerAttachment> DeploymentTrackerAttachments => Set<DeploymentTrackerAttachment>();
    public DbSet<DeploymentTrackerAttachmentContent> DeploymentTrackerAttachmentContents => Set<DeploymentTrackerAttachmentContent>();
    public DbSet<EmailOutboxMessage> EmailOutbox => Set<EmailOutboxMessage>();
    public DbSet<ContentBackfillMarker> ContentBackfillMarkers => Set<ContentBackfillMarker>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfiguration(new ProductConfiguration());
        modelBuilder.ApplyConfiguration(new ServiceConfiguration());
        modelBuilder.ApplyConfiguration(new ReleaseConfiguration());
        modelBuilder.ApplyConfiguration(new ReleaseItemConfiguration());
        modelBuilder.ApplyConfiguration(new DeploymentConfiguration());
        modelBuilder.ApplyConfiguration(new DeploymentEnvironmentConfiguration());
        modelBuilder.ApplyConfiguration(new PipelineConfiguration());
        modelBuilder.ApplyConfiguration(new AiInsightConfiguration());
        modelBuilder.ApplyConfiguration(new ProductMemberConfiguration());
        modelBuilder.ApplyConfiguration(new ServiceMemberConfiguration());
        modelBuilder.ApplyConfiguration(new DeploymentRequestConfiguration());
        modelBuilder.ApplyConfiguration(new EmailMessageConfiguration());
        modelBuilder.ApplyConfiguration(new DeploymentTrackerConfiguration());
        modelBuilder.ApplyConfiguration(new DeploymentTrackerRecipientConfiguration());
        modelBuilder.ApplyConfiguration(new DeploymentTrackerUpdateConfiguration());
        modelBuilder.ApplyConfiguration(new DeploymentTrackerUpdateVersionConfiguration());
        modelBuilder.ApplyConfiguration(new DeploymentTrackerAttachmentConfiguration());
        modelBuilder.ApplyConfiguration(new DeploymentTrackerAttachmentContentConfiguration());
        modelBuilder.ApplyConfiguration(new EmailOutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new ContentBackfillMarkerConfiguration());

        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.DisplayName).HasMaxLength(100);
        });
    }
}
