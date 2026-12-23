using ReleaseForge.Application.Deployments.Triage;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.Tests;

public class FailureTriageRunnerTests
{
    private const string Log = "Npgsql.PostgresException: 42P07: relation \"order_items\" already exists";

    private const string ValidAnswer =
        "{\"probableCause\":\"The migration creates an existing table.\",\"category\":\"database\",\"confidence\":\"high\",\"evidence\":[\"Npgsql.PostgresException: 42P07: relation \\\"order_items\\\" already exists\"],\"suggestedAction\":\"Mark the migration as applied.\"}";

    [Fact]
    public async Task RunAsync_ReturnsTheAnswerOnTheFirstValidResponse()
    {
        var client = new ScriptedAiClient(ValidAnswer);
        var runner = new FailureTriageRunner(client);

        var result = await runner.RunAsync("system", "user", Log, CancellationToken.None);

        Assert.NotNull(result.Answer);
        Assert.Null(result.Error);
        Assert.Equal(1, client.Calls);
        Assert.Equal("database", result.Answer!.Category);
    }

    [Fact]
    public async Task RunAsync_RetriesOnceWhenTheFirstAnswerIsNotJson()
    {
        var client = new ScriptedAiClient("not json", ValidAnswer);
        var runner = new FailureTriageRunner(client);

        var result = await runner.RunAsync("system", "user", Log, CancellationToken.None);

        Assert.NotNull(result.Answer);
        Assert.Equal(2, client.Calls);
        Assert.Contains("not valid JSON", client.Prompts[1]);
    }

    [Fact]
    public async Task RunAsync_FailsWhenBothAnswersAreInvalid()
    {
        var client = new ScriptedAiClient("not json", "{ \"category\": \"build\" }");
        var runner = new FailureTriageRunner(client);

        var result = await runner.RunAsync("system", "user", Log, CancellationToken.None);

        Assert.Null(result.Answer);
        Assert.NotNull(result.Error);
        Assert.Contains("First attempt", result.Error);
        Assert.Contains("Second attempt", result.Error);
        Assert.Equal(2, client.Calls);
    }

    [Fact]
    public async Task RunAsync_FailsWhenTheAiCallThrows()
    {
        var client = new ScriptedAiClient(new HttpRequestException("connection refused"));
        var runner = new FailureTriageRunner(client);

        var result = await runner.RunAsync("system", "user", Log, CancellationToken.None);

        Assert.Null(result.Answer);
        Assert.Contains("The AI call failed", result.Error);
        Assert.Equal(2, client.Calls);
    }

    private sealed class ScriptedAiClient : IAiClient
    {
        private readonly object[] _answers;

        public ScriptedAiClient(params object[] answers)
        {
            _answers = answers;
        }

        public int Calls { get; private set; }

        public List<string> Prompts { get; } = [];

        public Task<string> CompleteChatAsync(
            string system,
            IReadOnlyList<ReleaseForge.Application.Ports.AiChatMessage> messages,
            CancellationToken ct) => Task.FromResult(string.Empty);

        public Task<string> CompleteJsonAsync(string system, string user, CancellationToken ct)
        {
            Prompts.Add(user);
            var answer = _answers[Math.Min(Calls, _answers.Length - 1)];
            Calls++;

            return answer is Exception exception
                ? Task.FromException<string>(exception)
                : Task.FromResult((string)answer);
        }
    }
}
