using Wheelhouse.Application;
using Wheelhouse.Application.Workspaces;
using Wheelhouse.Application.Abstractions;
using Wheelhouse.Application.Workspaces.Commands;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Infrastructure.Workspaces.CommandHandlers;

/// <summary>Handles <see cref="WorkspaceDeleteCommand"/>; a workspace that still holds a product stays.</summary>
public sealed class WorkspaceDeleteCommandHandler(IWorkspacesRepository workspaces, IProductsRepository products)
    : ICommandHandler<WorkspaceDeleteCommand, AppResult<Unit>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<Unit>> HandleAsync(WorkspaceDeleteCommand request, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.GetByIdAsync(request.Id, cancellationToken);
        if (workspace is null)
            return AppResult<Unit>.Fail(AppErrorFactory.NotFound($"Workspace '{request.Id}' was not found."));
        if (await products.AnyInWorkspaceAsync(workspace.Id, cancellationToken))
            return AppResult<Unit>.Fail(AppErrorFactory.Conflict(
                $"Workspace '{workspace.Slug}' still holds products; move them to another workspace first."));

        if (await workspaces.DeleteAsync(workspace, cancellationToken) is Result.Failure failed)
            return AppResult<Unit>.Fail(failed.Error);
        return AppResult<Unit>.Ok(default);
    }
}
