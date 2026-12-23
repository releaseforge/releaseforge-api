using System.Text.Json;

namespace ReleaseForge.Application.Deployments.Triage;

/// <summary>The answer of the model, after validation against the prepared log.</summary>
internal sealed record TriageAnswer(
    string ProbableCause,
    string Category,
    string Confidence,
    IReadOnlyList<string> Evidence,
    string SuggestedAction)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static TriageAnswer? FromJson(string? payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
            return null;

        try
        {
            return JsonSerializer.Deserialize<TriageAnswer>(payloadJson, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
