using Wheelhouse.Application.Deployments.History.Models;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Application.Deployments.History.Queries;

/// <summary>Lists a failed export of the runner's inventory snapshot, until an export succeeds again.</summary>
public sealed record DeploymentInventoryExportQuery : IQuery<AppResult<IReadOnlyList<InventoryExportIssueDto>>>;
