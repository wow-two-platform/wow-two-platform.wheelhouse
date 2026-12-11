using FluentValidation;
using Wheelhouse.Domain.Integrations.Entities;

namespace Wheelhouse.Application.Integrations.Validators;

/// <summary>Validates an integration key row before the repository writes it; the SDK repository runs it on every create and update.</summary>
public sealed class IntegrationKeyEntityValidator : AbstractValidator<IntegrationKeyEntity>
{
    /// <summary>Configures the rules a stored key holds: the name its creation request states.</summary>
    public IntegrationKeyEntityValidator()
    {
        // The name reaches the audit trail as `key:<name>`, so it stays short and plain.
        RuleFor(x => x.Name)
            .Matches("^[A-Za-z0-9][A-Za-z0-9 ._-]{0,59}$")
            .WithMessage("Name must be 1-60 letters, digits, spaces, dots, dashes or underscores.");
    }
}
