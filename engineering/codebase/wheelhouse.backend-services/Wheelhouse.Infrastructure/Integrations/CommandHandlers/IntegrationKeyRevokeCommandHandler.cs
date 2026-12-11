using Wheelhouse.Infrastructure.Integrations.Mappers;
using Wheelhouse.Application;
using Wheelhouse.Application.Abstractions;
using Wheelhouse.Application.Integrations.Commands;
using Wheelhouse.Application.Integrations.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Infrastructure.Integrations.CommandHandlers;

/// <summary>Handles <see cref="IntegrationKeyRevokeCommand"/>; revoking a revoked key keeps its first revocation.</summary>
public sealed class IntegrationKeyRevokeCommandHandler(IIntegrationKeysRepository keys, TimeProvider time)
    : ICommandHandler<IntegrationKeyRevokeCommand, AppResult<IntegrationKeyDto>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IntegrationKeyDto>> HandleAsync(
        IntegrationKeyRevokeCommand request, CancellationToken cancellationToken)
    {
        var key = await keys.GetByIdAsync(request.Id, cancellationToken);
        if (key is null)
            return AppResult<IntegrationKeyDto>.Fail(AppErrorFactory.NotFound($"Integration key '{request.Id}' was not found."));

        if (key.RevokedAt is null)
        {
            key.RevokedAt = time.GetUtcNow();
            if (await keys.UpdateAsync(key, cancellationToken) is Result.Failure updateFailed)
                return AppResult<IntegrationKeyDto>.Fail(updateFailed.Error);
        }

        return AppResult<IntegrationKeyDto>.Ok(IntegrationKeyMapper.Map(key));
    }
}
