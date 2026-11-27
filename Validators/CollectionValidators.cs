using AiFlashcard.Api.Dtos;
using FluentValidation;

namespace AiFlashcard.Api.Validators;

public class CreateCollectionValidator : AbstractValidator<CreateCollectionRequest>
{
    public CreateCollectionValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Collection name is required.")
            .MaximumLength(100).WithMessage("Collection name must not exceed 100 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Description must not exceed 500 characters.");

        RuleFor(x => x.Color)
            .Matches("^#([0-9a-fA-F]{6}|[0-9a-fA-F]{3})$")
            .When(x => !string.IsNullOrWhiteSpace(x.Color))
            .WithMessage("Color must be a valid hex code (e.g. #6366f1).");
    }
}

public class UpdateCollectionValidator : AbstractValidator<UpdateCollectionRequest>
{
    public UpdateCollectionValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Collection name is required.")
            .MaximumLength(100).WithMessage("Collection name must not exceed 100 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Description must not exceed 500 characters.");

        RuleFor(x => x.Color)
            .Matches("^#([0-9a-fA-F]{6}|[0-9a-fA-F]{3})$")
            .When(x => !string.IsNullOrWhiteSpace(x.Color))
            .WithMessage("Color must be a valid hex code (e.g. #6366f1).");
    }
}
