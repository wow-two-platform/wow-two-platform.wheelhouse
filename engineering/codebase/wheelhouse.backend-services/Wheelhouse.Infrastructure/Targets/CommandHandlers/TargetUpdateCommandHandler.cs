using Wheelhouse.Infrastructure.Targets.Mappers;
using Wheelhouse.Application;
using Wheelhouse.Application.Abstractions;
using Wheelhouse.Application.Targets.Commands;
using Wheelhouse.Application.Targets.Models;
using Wheelhouse.Application.Targets.Services;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Infrastructure.Targets.CommandHandlers;

/// <summary>Handles <see cref="TargetUpdateCommand"/>; its product and server must exist, and one of
/// Wheelhouse's own environments must be exactly what it derives (<see cref="SelfTargets"/>).</summary>
public sealed class TargetUpdateCommandHandler(
    ITargetsRepository targets, IProductsRepository products, IServersRepository servers, IConsoleIdentity console)
    : ICommandHandler<TargetUpdateCommand, AppResult<TargetDto>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<TargetDto>> HandleAsync(TargetUpdateCommand request, CancellationToken cancellationToken)
    {
        var target = await targets.GetBySlugAsync(request.Slug, cancellationToken);
        if (target is null)
            return AppResult<TargetDto>.Fail(AppErrorFactory.NotFound($"Target '{request.Slug}' was not found."));
        var product = await products.GetBySlugAsync(request.Product, cancellationToken);
        if (product is null)
            return AppResult<TargetDto>.Fail(AppErrorFactory.Validation($"Product '{request.Product}' was not found."));
        var server = await servers.GetBySlugAsync(request.Server, cancellationToken);
        if (server is null)
            return AppResult<TargetDto>.Fail(AppErrorFactory.Validation($"Server '{request.Server}' was not found."));
        if (SelfTargets.IsSelf(product.Slug) && SelfTargets.Refusal(server, request.Environment, request.Network, request.Root,
                request.Settings, request.Sites, console.Host) is { } refusal)
            return AppResult<TargetDto>.Fail(AppErrorFactory.Validation(refusal));

        target.ProductId = product.Id;
        target.ServerId = server.Id;
        target.Environment = request.Environment;
        target.Network = request.Network;
        target.Root = request.Root;
        target.Settings = request.Settings;
        target.SmokeChecks = request.SmokeChecks;
        target.Sites = request.Sites;
        if (await targets.UpdateAsync(target, cancellationToken) is Result.Failure updateFailed)
            return AppResult<TargetDto>.Fail(updateFailed.Error);
        return AppResult<TargetDto>.Ok(TargetMapper.Map(target, product.Slug, server.Slug));
    }
}
