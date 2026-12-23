using System.Reflection;

namespace ReleaseForge.Infrastructure.Ai;

/// <summary>Reads the system prompt that is embedded in this assembly.</summary>
public sealed class TriagePromptProvider
{
    public const string ResourceName = "ReleaseForge.Infrastructure.Prompts.FailureTriage.v1.system.txt";

    private readonly Lazy<string> _systemPrompt = new(Load, LazyThreadSafetyMode.ExecutionAndPublication);

    public string SystemPrompt => _systemPrompt.Value;

    private static string Load()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded prompt '{ResourceName}' was not found.");

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Trim();
    }
}
