using FluentValidation;

namespace ReleaseForge.Application.Assistant;

internal sealed class AskAssistantQueryValidator : AbstractValidator<AskAssistantQuery>
{
    public const int MaxQuestionLength = 1000;
    public const int MaxHistoryCount = 12;
    public const int MaxHistoryContentLength = 2000;

    public AskAssistantQueryValidator()
    {
        RuleFor(x => x.Question)
            .NotEmpty()
            .WithMessage("A question is required.")
            .MaximumLength(MaxQuestionLength);

        When(x => x.History is not null, () =>
        {
            RuleFor(x => x.History!.Count)
                .LessThanOrEqualTo(MaxHistoryCount)
                .WithMessage($"History can hold at most {MaxHistoryCount} messages.");

            RuleForEach(x => x.History).ChildRules(message =>
            {
                message.RuleFor(m => m.Role)
                    .Must(role => role is "user" or "assistant")
                    .WithMessage("History roles must be user or assistant.");

                message.RuleFor(m => m.Content)
                    .NotNull()
                    .MaximumLength(MaxHistoryContentLength);
            });
        });
    }
}
