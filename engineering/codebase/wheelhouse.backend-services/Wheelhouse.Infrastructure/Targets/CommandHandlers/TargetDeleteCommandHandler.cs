using Wheelhouse.Application;
using Wheelhouse.Application.Abstractions;
using Wheelhouse.Application.Targets.Commands;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Infrastructure.Targets.CommandHandlers;

/// <summary>Handles <see cref="TargetDeleteCommand"/>.</summary>
public sealed class TargetDeleteCommandHandler(ITargetsRepository targets)
    : ICommandHandler<TargetDeleteCommand, AppResult<Unit>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<Unit>> HandleAsync(TargetDeleteCommand request, CancellationToken cancellationToken)
    {
        var target = await targets.GetBySlugAsync(request.Slug, cancellationToken);
        if (target is null)
            return AppResult<Unit>.Fail(AppErrorFactory.NotFound($"Target '{request.Slug}' was not found."));

        if (await targets.DeleteAsync(target, cancellationToken) is Result.Failure failed)
            return AppResult<Unit>.Fail(failed.Error);
        return AppResult<Unit>.Ok(default);
    }
}
