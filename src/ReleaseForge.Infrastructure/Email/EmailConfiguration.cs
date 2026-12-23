using Microsoft.Extensions.Configuration;
using ReleaseForge.Application.DeploymentTrackers.Emails;

namespace ReleaseForge.Infrastructure.Email;

/// <summary>
/// Reads the mail configuration. The primary keys are the ones documented in the README; the
/// fallbacks keep the older <c>SmtpSettings</c>/<c>EmailSettings</c> key names usable.
/// </summary>
internal static class EmailConfiguration
{
    public static DeploymentEmailSettings ReadSettings(IConfiguration configuration)
    {
        var publicBaseUrl = configuration["App:PublicBaseUrl"] ?? "http://localhost:3000";
        var fromAddress = ReadFromAddress(configuration);
        var fromName = configuration["Smtp:FromName"] ?? "ReleaseForge Deployments";

        var domain = configuration["DeploymentTracker:Email:MessageIdDomain"];

        if (string.IsNullOrWhiteSpace(domain))
        {
            var at = fromAddress.LastIndexOf('@');
            domain = at > 0 && at < fromAddress.Length - 1
                ? fromAddress[(at + 1)..]
                : DeploymentEmailSettings.DefaultMessageIdDomain;
        }

        var emailOnEdit = bool.TryParse(configuration["DeploymentTracker:Email:EmailOnEdit"], out var onEdit)
            && onEdit;

        return new DeploymentEmailSettings(publicBaseUrl, domain, fromAddress, fromName, emailOnEdit);
    }

    public static DeploymentEmailDefaults ReadDefaults(IConfiguration configuration)
    {
        var to = ReadAddresses(configuration.GetSection("DeploymentTracker:Email:DefaultRecipients:To"));

        if (to.Count == 0)
            to = EmailAddressList.Split(configuration["EmailSettings:DefaultRecipients:ToAddresses"]);

        var cc = ReadAddresses(configuration.GetSection("DeploymentTracker:Email:DefaultRecipients:Cc"));

        if (cc.Count == 0)
            cc = EmailAddressList.Split(configuration["EmailSettings:DefaultRecipients:CcAddresses"]);

        return new DeploymentEmailDefaults(to, cc);
    }

    public static string ReadFromAddress(IConfiguration configuration) =>
        configuration["Smtp:FromAddress"]
        ?? configuration["Smtp:FromEmail"]
        ?? configuration["EmailSettings:DefaultSender"]
        ?? "deployments@releaseforge.local";

    /// <summary>A section may be a JSON array or a single comma separated string.</summary>
    private static IReadOnlyList<string> ReadAddresses(IConfigurationSection section)
    {
        var entries = section.GetChildren()
            .Select(child => child.Value)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .SelectMany(value => EmailAddressList.Split(value))
            .ToList();

        return entries.Count > 0 ? entries : EmailAddressList.Split(section.Value);
    }
}
