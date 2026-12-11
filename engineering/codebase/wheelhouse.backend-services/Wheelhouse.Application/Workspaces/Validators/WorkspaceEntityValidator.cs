using FluentValidation;
using Wheelhouse.Application.Inventory.Extensions;
using Wheelhouse.Domain.Workspaces.Entities;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

namespace Wheelhouse.Application.Workspaces.Validators;

/// <summary>Validates a workspace row before the repository writes it; the SDK repository runs it on every create and update.</summary>
public sealed class WorkspaceEntityValidator : AbstractValidator<WorkspaceEntity>
{
    /// <summary>Configures the rules a stored workspace holds: the ones its creation request states.</summary>
    public WorkspaceEntityValidator()
    {
        RuleFor(x => x.Slug).MustBeNameSlug();
        RuleFor(x => x.Name).MustBeDisplayName();
        RuleFor(x => x.Description).MaximumLength(200);
    }
}
