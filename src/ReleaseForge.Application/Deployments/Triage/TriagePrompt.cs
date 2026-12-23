namespace ReleaseForge.Application.Deployments.Triage;

internal static class TriagePrompt
{
    public static string BuildUserPrompt(
        string serviceName,
        string serviceType,
        string environment,
        string version,
        string previousVersion,
        string? commits,
        string log,
        int lineCount)
    {
        return string.Join('\n',
        [
            $"Service: {serviceName} ({serviceType})",
            $"Environment: {environment}",
            $"Version: {version}",
            $"Previous successful version: {previousVersion}",
            string.Empty,
            "Recent commits:",
            string.IsNullOrWhiteSpace(commits) ? "not available" : commits,
            string.Empty,
            $"Log (last {lineCount} lines):",
            log
        ]);
    }
}
