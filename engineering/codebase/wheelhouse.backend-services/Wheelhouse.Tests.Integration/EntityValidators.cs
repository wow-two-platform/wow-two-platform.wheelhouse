using Wheelhouse.Application.Integrations.Validators;
using Wheelhouse.Application.Pins.Validators;
using Wheelhouse.Application.Products.Validators;
using Wheelhouse.Application.Servers.Validators;
using Wheelhouse.Application.Targets.Validators;
using Wheelhouse.Application.Vaults.Validators;
using Wheelhouse.Application.Workspaces.Validators;
using Wheelhouse.Domain.Integrations.Entities;
using Wheelhouse.Domain.Pins.Entities;
using Wheelhouse.Domain.Products.Entities;
using Wheelhouse.Domain.Servers.Entities;
using Wheelhouse.Domain.Targets.Entities;
using Wheelhouse.Domain.Vaults.Entities;
using Wheelhouse.Domain.Workspaces.Entities;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace Wheelhouse.Tests.Integration;

/// <summary>Builds the entity validators the repositories take, the way the host registers them, for tests that construct a
/// repository by hand.</summary>
internal static class EntityValidators
{
    /// <summary>Gets the workspace validator.</summary>
    public static IValidator<WorkspaceEntity> Workspaces { get; } = new FluentValidationAdapter<WorkspaceEntity>([new WorkspaceEntityValidator()]);

    /// <summary>Gets the server validator.</summary>
    public static IValidator<ServerEntity> Servers { get; } = new FluentValidationAdapter<ServerEntity>([new ServerEntityValidator()]);

    /// <summary>Gets the vault validator.</summary>
    public static IValidator<VaultEntity> Vaults { get; } = new FluentValidationAdapter<VaultEntity>([new VaultEntityValidator()]);

    /// <summary>Gets the product validator.</summary>
    public static IValidator<ProductEntity> Products { get; } = new FluentValidationAdapter<ProductEntity>([new ProductEntityValidator()]);

    /// <summary>Gets the integration key validator.</summary>
    public static IValidator<IntegrationKeyEntity> IntegrationKeys { get; } =
        new FluentValidationAdapter<IntegrationKeyEntity>([new IntegrationKeyEntityValidator()]);

    /// <summary>Gets the target validator.</summary>
    public static IValidator<TargetEntity> Targets { get; } = new FluentValidationAdapter<TargetEntity>([new TargetEntityValidator()]);

    /// <summary>Gets the pin validator.</summary>
    public static IValidator<PinEntity> Pins { get; } = new FluentValidationAdapter<PinEntity>([new PinEntityValidator()]);
}
