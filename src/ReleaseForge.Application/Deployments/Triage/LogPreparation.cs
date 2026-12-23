using ReleaseForge.Domain.Common;

namespace ReleaseForge.Application.Deployments.Triage;

/// <summary>Prepares deployment log text before it leaves the API.</summary>
internal static class LogPreparation
{
    public const int MaxLines = 120;

    /// <summary>Last <paramref name="maxLines"/> lines, no blank lines, no consecutive duplicates, secrets masked.</summary>
    public static IReadOnlyList<string> PrepareLines(string? logText, int maxLines = MaxLines)
    {
        var lines = RemoveBlankAndDuplicateLines(TrimLines(logText, maxLines));
        return lines.Select(Redact).ToList();
    }

    public static string PrepareText(string? logText, int maxLines = MaxLines)
    {
        return string.Join("\n", PrepareLines(logText, maxLines));
    }

    public static IReadOnlyList<string> TrimLines(string? logText, int maxLines)
    {
        if (string.IsNullOrWhiteSpace(logText) || maxLines <= 0)
            return [];

        var lines = logText
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n');

        return lines.Length <= maxLines ? lines : lines[^maxLines..];
    }

    public static IReadOnlyList<string> RemoveBlankAndDuplicateLines(IReadOnlyList<string> lines)
    {
        var result = new List<string>(lines.Count);
        string? previous = null;

        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            if (previous is not null && string.Equals(previous, line, StringComparison.Ordinal))
                continue;

            result.Add(line);
            previous = line;
        }

        return result;
    }

    public static string Redact(string line) => SecretRedactor.Redact(line);
}
