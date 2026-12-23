using MediatR;

namespace ReleaseForge.Application.Assistant;

/// <summary>A question for the local Ollama assistant, with optional earlier chat turns.</summary>
public sealed record AssistantMessageDto(string Role, string Content);

public sealed record AskAssistantQuery(
    string Question,
    IReadOnlyList<AssistantMessageDto>? History) : IRequest<AssistantAnswerDto>;

public sealed record AssistantAnswerDto(string Answer);
