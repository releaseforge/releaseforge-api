namespace ReleaseForge.Infrastructure.Email;

/// <summary>
/// SMTP connection. Credentials must come from user-secrets or environment variables, never
/// from appsettings.json in source control.
/// </summary>
internal sealed record SmtpSettings(
    string Host,
    int Port,
    bool UseStartTls,
    string User,
    string Password,
    string FromAddress,
    string FromName,
    bool Enabled,
    int TimeoutSeconds)
{
    public static SmtpSettings Read(Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        var smtp = configuration.GetSection("Smtp");
        var legacy = configuration.GetSection("EmailSettings:SmtpConfiguration");

        var host = smtp["Host"] ?? legacy["ServerName"] ?? "localhost";
        var port = ReadInt(smtp["Port"] ?? legacy["Port"], 587);
        var useStartTls = ReadBool(smtp["UseStartTls"] ?? smtp["EnableSsl"] ?? legacy["EnableSsl"], port != 25);
        var user = smtp["User"] ?? smtp["Username"] ?? legacy["UserName"] ?? string.Empty;
        var password = smtp["Password"] ?? legacy["Password"] ?? string.Empty;

        var fromAddress = EmailConfiguration.ReadFromAddress(configuration);
        var fromName = smtp["FromName"] ?? "ReleaseForge Deployments";

        return new SmtpSettings(
            host,
            port,
            useStartTls,
            user,
            password,
            fromAddress,
            fromName,
            ReadBool(smtp["Enabled"], false),
            ReadInt(smtp["TimeoutSeconds"], 20));
    }

    private static int ReadInt(string? value, int fallback) =>
        int.TryParse(value, out var parsed) && parsed > 0 ? parsed : fallback;

    private static bool ReadBool(string? value, bool fallback) =>
        bool.TryParse(value, out var parsed) ? parsed : fallback;
}
