using Wheelhouse.Infrastructure.Integrations.Mappers;
using Wheelhouse.Application;
using Wheelhouse.Application.Abstractions;
using Wheelhouse.Application.Integrations.Commands;
using Wheelhouse.Application.Integrations.Models;
using Wheelhouse.Domain.Integrations.Entities;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Infrastructure.Integrations.CommandHandlers;

/// <summary>Handles <see cref="IntegrationKeyCreateCommand"/>; a live key's name stays unique, since it names the
/// caller in the audit trail.</summary>
public sealed class IntegrationKeyCreateCommandHandler(
    IIntegrationKeysRepository keys, ApiKeySecretFactory secrets, IActorContext actorContext)
    : ICommandHandler<IntegrationKeyCreateCommand, AppResult<IntegrationKeyWithSecretDto>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IntegrationKeyWithSecretDto>> HandleAsync(
        IntegrationKeyCreateCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var existing = await keys.GetAllAsync(cancellationToken);
        if (existing.Any(key => key.RevokedAt is null && string.Equals(key.Name, name, StringComparison.OrdinalIgnoreCase)))
            return AppResult<IntegrationKeyWithSecretDto>.Fail(AppErrorFactory.Conflict($"A live key is already named '{name}'."));

        var secret = secrets.Create();
        var key = new IntegrationKeyEntity
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            Prefix = secret.Prefix,
            Hash = secret.Hash,
            Scopes = string.Join(' ', request.Scopes.Distinct(StringComparer.Ordinal)),
            CreatedBy = actorContext.Actor,
        };
        if ((await keys.CreateAsync(key, cancellationToken)).IsFailure(out var error, out _))
            return AppResult<IntegrationKeyWithSecretDto>.Fail(error);

        return AppResult<IntegrationKeyWithSecretDto>.Ok(
            new IntegrationKeyWithSecretDto { Key = IntegrationKeyMapper.Map(key), Secret = secret.Secret });
    }
}
