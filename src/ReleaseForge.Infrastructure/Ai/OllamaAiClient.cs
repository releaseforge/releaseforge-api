using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Infrastructure.Ai;

/// <summary>Local Ollama server, native <c>/api/chat</c> endpoint.</summary>
internal sealed class OllamaAiClient(HttpClient httpClient, IOptions<AiSettings> settings) : IAiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Task<string> CompleteJsonAsync(string system, string user, CancellationToken ct) =>
        SendAsync(
            system,
            [new AiChatMessage("user", user)],
            jsonMode: true,
            temperature: 0.1,
            ct);

    public Task<string> CompleteChatAsync(
        string system,
        IReadOnlyList<AiChatMessage> messages,
        CancellationToken ct) =>
        SendAsync(system, messages, jsonMode: false, temperature: 0.2, ct);

    private async Task<string> SendAsync(
        string system,
        IReadOnlyList<AiChatMessage> messages,
        bool jsonMode,
        double temperature,
        CancellationToken ct)
    {
        var payloadMessages = new List<object>(messages.Count + 1)
        {
            new { role = "system", content = system }
        };

        payloadMessages.AddRange(messages.Select(message => (object)new
        {
            role = message.Role,
            content = message.Content
        }));

        var request = new
        {
            model = settings.Value.Model,
            stream = false,
            format = jsonMode ? "json" : null,
            options = new { temperature, num_ctx = 8192 },
            messages = payloadMessages
        };

        using var response = await httpClient.PostAsJsonAsync("api/chat", request, JsonOptions, ct);
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));

        if (!document.RootElement.TryGetProperty("message", out var message) ||
            !message.TryGetProperty("content", out var content))
        {
            throw new InvalidOperationException("The AI response has no message content.");
        }

        return (content.GetString() ?? string.Empty).Trim();
    }
}
