using Wheelhouse.Application;
using Wheelhouse.Application.Vaults;
using Wheelhouse.Application.Abstractions;
using Wheelhouse.Application.Vaults.Commands;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Infrastructure.Vaults.CommandHandlers;

/// <summary>Handles <see cref="VaultDeleteCommand"/>.</summary>
public sealed class VaultDeleteCommandHandler(IVaultsRepository vaults)
    : ICommandHandler<VaultDeleteCommand, AppResult<Unit>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<Unit>> HandleAsync(VaultDeleteCommand request, CancellationToken cancellationToken)
    {
        var vault = await vaults.GetBySlugAsync(request.Slug, cancellationToken);
        if (vault is null)
            return AppResult<Unit>.Fail(AppErrorFactory.NotFound($"Vault '{request.Slug}' was not found."));

        if (await vaults.DeleteAsync(vault, cancellationToken) is Result.Failure failed)
            return AppResult<Unit>.Fail(failed.Error);
        return AppResult<Unit>.Ok(default);
    }
}
