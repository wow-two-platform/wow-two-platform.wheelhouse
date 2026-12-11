using Wheelhouse.Application;
using Wheelhouse.Application.Vaults;
using Wheelhouse.Application.Abstractions;
using Wheelhouse.Application.Vaults.Commands;
using Wheelhouse.Application.Vaults.Models;
using Wheelhouse.Domain.Vaults.Entities;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Infrastructure.Vaults.CommandHandlers;

/// <summary>Handles <see cref="VaultCreateCommand"/>; the vault opens nothing until its administrator password is on
/// the control host.</summary>
public sealed class VaultCreateCommandHandler(IVaultsRepository vaults, IServersRepository servers)
    : ICommandHandler<VaultCreateCommand, AppResult<VaultDto>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<VaultDto>> HandleAsync(VaultCreateCommand request, CancellationToken cancellationToken)
    {
        if (await vaults.GetBySlugAsync(request.Slug, cancellationToken) is not null)
            return AppResult<VaultDto>.Fail(AppErrorFactory.Conflict($"A vault is already named '{request.Slug}'."));
        var server = await servers.GetBySlugAsync(request.Server, cancellationToken);
        if (server is null)
            return AppResult<VaultDto>.Fail(AppErrorFactory.Validation($"Server '{request.Server}' was not found."));

        if ((await vaults.CreateAsync(new VaultEntity
        {
            Id = Guid.CreateVersion7(),
            Slug = request.Slug,
            Name = request.Name.Trim(),
            ServerId = server.Id,
            Url = request.Url.TrimEnd('/'),
        }, cancellationToken)).IsFailure(out var error, out var vault))
            return AppResult<VaultDto>.Fail(error);
        return AppResult<VaultDto>.Ok(new VaultDto { Slug = vault.Slug, Name = vault.Name, Server = server.Slug, Url = vault.Url });
    }
}
