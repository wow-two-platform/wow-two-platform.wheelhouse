using Wheelhouse.Application.Workspaces.Models;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Application.Workspaces.Queries;

/// <summary>Represents a query to get every workspace, in the owner's order.</summary>
public sealed record WorkspaceGetAllQuery : IQuery<AppResult<IReadOnlyList<WorkspaceDto>>>;
