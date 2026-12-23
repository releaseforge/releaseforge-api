using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.Deployments.Triage;

/// <summary>Calls the model and validates its answer. Retries once on a bad answer.</summary>
internal sealed class FailureTriageRunner(IAiClient aiClient)
{
    private const string RetryNote =
        "\n\nYour previous answer was not valid JSON. Reply with JSON only, using the keys " +
        "probableCause, category, confidence, evidence and suggestedAction.";

    public async Task<TriageRunResult> RunAsync(
        string systemPrompt,
        string userPrompt,
        string log,
        CancellationToken cancellationToken)
    {
        var first = await TryCompleteAsync(systemPrompt, userPrompt, log, cancellationToken);
        if (first.Answer is not null)
            return first;

        var second = await TryCompleteAsync(systemPrompt, userPrompt + RetryNote, log, cancellationToken);
        if (second.Answer is not null)
            return second;

        return TriageRunResult.Failure($"First attempt: {first.Error} Second attempt: {second.Error}");
    }

    private async Task<TriageRunResult> TryCompleteAsync(
        string systemPrompt,
        string userPrompt,
        string log,
        CancellationToken cancellationToken)
    {
        string answerJson;

        try
        {
            answerJson = await aiClient.CompleteJsonAsync(systemPrompt, userPrompt, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return TriageRunResult.Failure($"The AI call failed: {exception.Message}");
        }

        var answer = TriageAnswerParser.TryParse(answerJson, log, out var error);
        return answer is null
            ? TriageRunResult.Failure(error ?? "The model answer is invalid.")
            : TriageRunResult.Success(answer);
    }
}

internal sealed record TriageRunResult(TriageAnswer? Answer, string? Error)
{
    public static TriageRunResult Success(TriageAnswer answer) => new(answer, null);

    public static TriageRunResult Failure(string error) => new(null, error);
}
