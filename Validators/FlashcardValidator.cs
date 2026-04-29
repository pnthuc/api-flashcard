using FluentValidation;
using AiFlashcard.Api.Dtos;
using AiFlashcard.Api.Models;

namespace AiFlashcard.Api.Validators;

public class FlashcardReviewValidator : AbstractValidator<ReviewRequest>
{
    public FlashcardReviewValidator()
    {
        
        RuleFor(x => x.Quality)
            .InclusiveBetween(1, 5)
            .WithMessage("Quality rating must be between 1 (Hard) and 5 (Easy).");
    }
}

public class FlashcardCreateValidator : AbstractValidator<Flashcard>
{
    public FlashcardCreateValidator()
    {
        RuleFor(x => x.Question).NotEmpty().WithMessage("Question can not be empty.");
        RuleFor(x => x.Answer).NotEmpty().WithMessage("Answer can not be empty.");
    }
}

public class FlashcardUpdateValidator : AbstractValidator<FlashcardResponse>
{
    public FlashcardUpdateValidator()
    {
        RuleFor(x => x.Question).NotEmpty().WithMessage("Question can not be empty.");
        RuleFor(x => x.Answer).NotEmpty().WithMessage("Answer can not be empty.");
    }
}