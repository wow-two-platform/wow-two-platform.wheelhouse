using Wheelhouse.Infrastructure.Workspaces.Mappers;
using Wheelhouse.Infrastructure.Workspaces;
using Wheelhouse.Application;
using Wheelhouse.Application.Workspaces;
using Wheelhouse.Application.Abstractions;
using Wheelhouse.Application.Workspaces.Commands;
using Wheelhouse.Application.Workspaces.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Infrastructure.Workspaces.CommandHandlers;

/// <summary>Handles <see cref="WorkspaceUpdateCommand"/>.</summary>
public sealed class WorkspaceUpdateCommandHandler(IWorkspacesRepository workspaces)
    : ICommandHandler<WorkspaceUpdateCommand, AppResult<WorkspaceDto>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<WorkspaceDto>> HandleAsync(WorkspaceUpdateCommand request, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.GetByIdAsync(request.Id, cancellationToken);
        if (workspace is null)
            return AppResult<WorkspaceDto>.Fail(AppErrorFactory.NotFound($"Workspace '{request.Id}' was not found."));

        workspace.Name = request.Name.Trim();
        workspace.Description = WorkspaceText.Description(request.Description);
        if (await workspaces.UpdateAsync(workspace, cancellationToken) is Result.Failure updateFailed)
            return AppResult<WorkspaceDto>.Fail(updateFailed.Error);
        return AppResult<WorkspaceDto>.Ok(WorkspaceMapper.Map(workspace));
    }
}
