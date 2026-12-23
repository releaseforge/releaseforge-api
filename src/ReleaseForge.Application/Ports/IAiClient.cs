namespace ReleaseForge.Application.Ports;

/// <summary>One local AI call. JSON answers are used by triage; chat answers by the assistant.</summary>
public interface IAiClient
{
    Task<string> CompleteJsonAsync(string system, string user, CancellationToken ct);

    Task<string> CompleteChatAsync(
        string system,
        IReadOnlyList<AiChatMessage> messages,
        CancellationToken ct);
}

/// <summary>One turn in a chat with the local model. Role is "user" or "assistant".</summary>
public sealed record AiChatMessage(string Role, string Content);
