using FluentValidation;
using Wheelhouse.Application.Inventory.Extensions;
using Wheelhouse.Domain.Vaults.Entities;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

namespace Wheelhouse.Application.Vaults.Validators;

/// <summary>Validates a vault row before the repository writes it; the SDK repository runs it on every create and update.</summary>
public sealed class VaultEntityValidator : AbstractValidator<VaultEntity>
{
    /// <summary>Configures the rules a stored vault holds: the ones its creation request states for its own fields.</summary>
    public VaultEntityValidator()
    {
        RuleFor(x => x.Slug).MustBeNameSlug();
        RuleFor(x => x.Name).MustBeDisplayName();
        RuleFor(x => x.Url).MustMatch(FormatPatternConstants.HttpEndpoint, "an address such as http://vault:8080");
    }
}
