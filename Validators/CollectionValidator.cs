using AiFlashcard.Api.Models;
using FluentValidation;

public class CollectionValidator : AbstractValidator<Collection>
{
    public CollectionValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Collection names must have a name.")
            .MaximumLength(50).WithMessage("Collection names must be less than 50 characters.");
    }
}