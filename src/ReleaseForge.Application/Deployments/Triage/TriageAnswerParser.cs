using System.Text.Json;

namespace ReleaseForge.Application.Deployments.Triage;

/// <summary>Turns the model answer into a <see cref="TriageAnswer"/>, or reports why it cannot.</summary>
internal static class TriageAnswerParser
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly string[] Categories =
    [
        "build", "test", "config", "dependency", "database", "auth", "network", "infrastructure", "unknown"
    ];

    public static TriageAnswer? TryParse(string? json, string log, out string? error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(json))
        {
            error = "The model returned an empty answer.";
            return null;
        }

        RawAnswer? raw;
        try
        {
            raw = JsonSerializer.Deserialize<RawAnswer>(StripCodeFence(json), Options);
        }
        catch (JsonException exception)
        {
            error = $"The model answer is not valid JSON: {exception.Message}";
            return null;
        }

        if (raw is null ||
            string.IsNullOrWhiteSpace(raw.ProbableCause) ||
            string.IsNullOrWhiteSpace(raw.SuggestedAction))
        {
            error = "The model answer is missing the probable cause or the suggested action.";
            return null;
        }

        var evidence = ValidateEvidence(raw.Evidence, log);

        var confidence = NormalizeConfidence(raw.Confidence);
        if (evidence.Count == 0)
            confidence = "low";

        return new TriageAnswer(
            raw.ProbableCause.Trim(),
            NormalizeCategory(raw.Category),
            confidence,
            evidence,
            raw.SuggestedAction.Trim());
    }

    /// <summary>Keeps only the evidence lines that appear in the log, unchanged.</summary>
    public static IReadOnlyList<string> ValidateEvidence(IEnumerable<string>? evidence, string log)
    {
        if (evidence is null)
            return [];

        return evidence
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => line.Trim())
            .Where(line => log.Contains(line, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    public static string NormalizeCategory(string? category)
    {
        var value = category?.Trim().ToLowerInvariant() ?? string.Empty;
        return Categories.Contains(value) ? value : "unknown";
    }

    public static string NormalizeConfidence(string? confidence)
    {
        return confidence?.Trim().ToLowerInvariant() switch
        {
            "high" => "high",
            "medium" => "medium",
            _ => "low"
        };
    }

    private static string StripCodeFence(string json)
    {
        var text = json.Trim();

        if (!text.StartsWith("```", StringComparison.Ordinal))
            return text;

        var firstLineEnd = text.IndexOf('\n');
        if (firstLineEnd < 0)
            return text;

        text = text[(firstLineEnd + 1)..];
        var fenceEnd = text.LastIndexOf("```", StringComparison.Ordinal);
        return fenceEnd >= 0 ? text[..fenceEnd].TrimEnd() : text.Trim();
    }

    private sealed class RawAnswer
    {
        public string? ProbableCause { get; set; }
        public string? Category { get; set; }
        public string? Confidence { get; set; }
        public List<string>? Evidence { get; set; }
        public string? SuggestedAction { get; set; }
    }
}
