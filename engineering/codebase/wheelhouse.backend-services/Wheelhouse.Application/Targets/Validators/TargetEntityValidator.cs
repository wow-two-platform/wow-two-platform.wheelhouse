using FluentValidation;
using Wheelhouse.Application.Inventory.Extensions;
using Wheelhouse.Domain.Targets.Entities;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

namespace Wheelhouse.Application.Targets.Validators;

/// <summary>Validates a target row before the repository writes it; the SDK repository runs it on every create and update.</summary>
public sealed class TargetEntityValidator : AbstractValidator<TargetEntity>
{
    /// <summary>Configures the rules a stored target holds: the ones its creation request states for its own scalar fields.</summary>
    public TargetEntityValidator()
    {
        RuleFor(x => x.Slug).MustBeNameSlug();
        RuleFor(x => x.Environment).IsInEnum();
        RuleFor(x => x.Network).MustMatch(FormatPatternConstants.DockerNetwork, "a Docker network name");
        RuleFor(x => x.Root)
            .Must(root => root is not null && root.StartsWith('/') && root.TrimEnd('/') is not ("" or "/tmp" or "/srv")
                && !root.Contains("..", StringComparison.Ordinal) && root.Length <= 200)
            .WithMessage("'{PropertyName}' must be a dedicated absolute folder, such as /srv/wheelhouse.");
    }
}
