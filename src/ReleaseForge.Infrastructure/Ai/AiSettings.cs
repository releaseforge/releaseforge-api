namespace ReleaseForge.Infrastructure.Ai;

public sealed class AiSettings
{
    public const string SectionName = "Ai";

    public string BaseUrl { get; set; } = "http://localhost:11434";
    public string Model { get; set; } = "llama3.2:3b";
    public int TimeoutSeconds { get; set; } = 180;
}
