using AiFlashcard.Api.Dtos;
using FluentValidation;

namespace AiFlashcard.Api.Validators;

public class CreateFlashcardValidator : AbstractValidator<CreateFlashcardRequest>
{
    public CreateFlashcardValidator()
    {
        RuleFor(x => x.Question)
            .NotEmpty().WithMessage("Question cannot be empty.")
            .MaximumLength(2000).WithMessage("Question must not exceed 2000 characters.");

        RuleFor(x => x.Answer)
            .NotEmpty().WithMessage("Answer cannot be empty.")
            .MaximumLength(4000).WithMessage("Answer must not exceed 4000 characters.");

        RuleFor(x => x.Hint)
            .MaximumLength(1000).WithMessage("Hint must not exceed 1000 characters.");

        RuleFor(x => x.Explanation)
            .MaximumLength(4000).WithMessage("Explanation must not exceed 4000 characters.");
    }
}

public class UpdateFlashcardValidator : AbstractValidator<UpdateFlashcardRequest>
{
    public UpdateFlashcardValidator()
    {
        RuleFor(x => x.Question)
            .NotEmpty().WithMessage("Question cannot be empty.")
            .MaximumLength(2000).WithMessage("Question must not exceed 2000 characters.");

        RuleFor(x => x.Answer)
            .NotEmpty().WithMessage("Answer cannot be empty.")
            .MaximumLength(4000).WithMessage("Answer must not exceed 4000 characters.");

        RuleFor(x => x.Hint)
            .MaximumLength(1000).WithMessage("Hint must not exceed 1000 characters.");

        RuleFor(x => x.Explanation)
            .MaximumLength(4000).WithMessage("Explanation must not exceed 4000 characters.");
    }
}

public class ReviewRequestValidator : AbstractValidator<ReviewRequest>
{
    private static readonly HashSet<string> SupportedAlgorithms = new(StringComparer.OrdinalIgnoreCase)
    {
        "FSRS", "SM2"
    };

    public ReviewRequestValidator()
    {
        RuleFor(x => x.EffectiveScore)
            .InclusiveBetween(1, 5)
            .WithMessage("Rating/Quality must be between 1 and 5 (FSRS: 1=Again, 2=Hard, 3=Good, 4=Easy; SM2: 1..5).");

        RuleFor(x => x.Algorithm)
            .Must(a => SupportedAlgorithms.Contains(a ?? "FSRS"))
            .WithMessage("Algorithm must be 'FSRS' or 'SM2'.");

        RuleFor(x => x.DurationMs)
            .GreaterThanOrEqualTo(0)
            .LessThanOrEqualTo(3_600_000)
            .When(x => x.DurationMs.HasValue);
    }
}

public class ImportCardsValidator : AbstractValidator<ImportCardsRequest>
{
    public ImportCardsValidator()
    {
        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("Import content cannot be empty.")
            .MaximumLength(500_000).WithMessage("Import payload is too large.");
    }
}

public class AiGenerateCardsValidator : AbstractValidator<AiGenerateCardsRequest>
{
    public AiGenerateCardsValidator()
    {
        RuleFor(x => x)
            .Must(x => !string.IsNullOrWhiteSpace(x.Topic) || !string.IsNullOrWhiteSpace(x.SourceText))
            .WithMessage("Either Topic or SourceText must be provided.");

        RuleFor(x => x.Count)
            .InclusiveBetween(1, 25)
            .WithMessage("Count must be between 1 and 25 cards.");

        RuleFor(x => x.SourceText)
            .MaximumLength(60_000)
            .WithMessage("SourceText must not exceed 60,000 characters.");
    }
}
