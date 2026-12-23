using ReleaseForge.Application.Deployments.Triage;

namespace ReleaseForge.Application.Tests;

public class TriageAnswerParserTests
{
    private const string Log = """
        Applying migration '20261118103000_AddOrders'.
        Npgsql.PostgresException (0x80004005): 42P07: relation "order_items" already exists
        Deployment failed.
        """;

    [Fact]
    public void TryParse_KeepsOnlyEvidenceLinesThatAppearInTheLog()
    {
        var json = """
            {
              "probableCause": "The migration creates an existing table.",
              "category": "database",
              "confidence": "high",
              "evidence": [
                "Npgsql.PostgresException (0x80004005): 42P07: relation \"order_items\" already exists",
                "A line the model invented",
                "Deployment failed."
              ],
              "suggestedAction": "Drop the duplicate migration or mark it as applied."
            }
            """;

        var answer = TriageAnswerParser.TryParse(json, Log, out var error);

        Assert.Null(error);
        Assert.NotNull(answer);
        Assert.Equal(2, answer!.Evidence.Count);
        Assert.DoesNotContain("A line the model invented", answer.Evidence);
        Assert.Equal("database", answer.Category);
        Assert.Equal("high", answer.Confidence);
    }

    [Fact]
    public void TryParse_SetsLowConfidenceWhenAllEvidenceIsDropped()
    {
        var json = """
            {
              "probableCause": "Something failed.",
              "category": "build",
              "confidence": "high",
              "evidence": ["not in the log"],
              "suggestedAction": "Read the pipeline output."
            }
            """;

        var answer = TriageAnswerParser.TryParse(json, Log, out _);

        Assert.NotNull(answer);
        Assert.Empty(answer!.Evidence);
        Assert.Equal("low", answer.Confidence);
    }

    [Theory]
    [InlineData("{\"probableCause\":\"x\",\"suggestedAction\":\"y\",\"category\":\"banana\",\"confidence\":\"certain\"}", "unknown", "low")]
    [InlineData("{\"probableCause\":\"x\",\"suggestedAction\":\"y\"}", "unknown", "low")]
    public void TryParse_NormalizesUnknownCategoryAndConfidence(string json, string category, string confidence)
    {
        var answer = TriageAnswerParser.TryParse(json, Log, out _);

        Assert.NotNull(answer);
        Assert.Equal(category, answer!.Category);
        Assert.Equal(confidence, answer.Confidence);
    }

    [Fact]
    public void TryParse_RejectsTextThatIsNotJson()
    {
        var answer = TriageAnswerParser.TryParse("I think the database is down.", Log, out var error);

        Assert.Null(answer);
        Assert.NotNull(error);
    }

    [Fact]
    public void TryParse_RejectsAnAnswerWithoutTheRequiredFields()
    {
        var answer = TriageAnswerParser.TryParse("{\"category\":\"build\"}", Log, out var error);

        Assert.Null(answer);
        Assert.NotNull(error);
    }

    [Fact]
    public void TryParse_AcceptsJsonInsideACodeFence()
    {
        var json = """
            ```json
            {"probableCause":"The table exists.","category":"database","confidence":"medium","evidence":[],"suggestedAction":"Fix the migration."}
            ```
            """;

        var answer = TriageAnswerParser.TryParse(json, Log, out _);

        Assert.NotNull(answer);
        Assert.Equal("The table exists.", answer!.ProbableCause);
    }

    [Fact]
    public void ToJson_RoundTripsThroughFromJson()
    {
        var answer = TriageAnswerParser.TryParse(
            "{\"probableCause\":\"x\",\"category\":\"config\",\"confidence\":\"medium\",\"evidence\":[\"Deployment failed.\"],\"suggestedAction\":\"Fix the config.\"}",
            Log,
            out _)!;

        var restored = TriageAnswer.FromJson(answer.ToJson());

        Assert.NotNull(restored);
        Assert.Equal(answer.ProbableCause, restored!.ProbableCause);
        Assert.Equal(answer.Category, restored.Category);
        Assert.Equal(answer.Confidence, restored.Confidence);
        Assert.Equal(answer.SuggestedAction, restored.SuggestedAction);
        Assert.Equal(answer.Evidence, restored.Evidence);
    }
}
