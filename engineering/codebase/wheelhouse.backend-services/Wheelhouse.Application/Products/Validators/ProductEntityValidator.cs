using FluentValidation;
using Wheelhouse.Application.Inventory.Extensions;
using Wheelhouse.Domain.Products.Entities;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

namespace Wheelhouse.Application.Products.Validators;

/// <summary>Validates a product row before the repository writes it; the SDK repository runs it on every create and update.</summary>
public sealed class ProductEntityValidator : AbstractValidator<ProductEntity>
{
    /// <summary>Configures the rules a stored product holds: the ones its creation request states for its own fields.</summary>
    public ProductEntityValidator()
    {
        RuleFor(x => x.Slug).MustBeNameSlug();
        RuleFor(x => x.Name).MustBeDisplayName();
        RuleFor(x => x.Description).MaximumLength(200);
        RuleFor(x => x.Repository).MustMatch(FormatPatternConstants.GitHubRepository, "a GitHub repository as owner/name");
        RuleFor(x => x.DefaultBranch).MustMatch(FormatPatternConstants.GitBranch, "a branch name");
        RuleFor(x => x.Deploy).IsInEnum();
    }
}
