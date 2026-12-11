using Wheelhouse.Application;
using Wheelhouse.Application.Abstractions;
using Wheelhouse.Application.Pins.Commands;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Infrastructure.Pins.CommandHandlers;

/// <summary>Handles <see cref="PinDeleteCommand"/>; another owner's pin reads as not found.</summary>
public sealed class PinDeleteCommandHandler(IPinsRepository pins, IActorContext actorContext)
    : ICommandHandler<PinDeleteCommand, AppResult<Unit>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<Unit>> HandleAsync(PinDeleteCommand request, CancellationToken cancellationToken)
    {
        var pin = await pins.GetByIdAsync(request.Id, cancellationToken);
        if (pin is null || pin.Owner != actorContext.Actor)
            return AppResult<Unit>.Fail(AppErrorFactory.NotFound($"Pin '{request.Id}' was not found."));

        if (await pins.DeleteAsync(pin, cancellationToken) is Result.Failure failed)
            return AppResult<Unit>.Fail(failed.Error);
        return AppResult<Unit>.Ok(default);
    }
}
