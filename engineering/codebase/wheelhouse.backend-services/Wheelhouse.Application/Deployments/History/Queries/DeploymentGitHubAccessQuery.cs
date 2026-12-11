using Wheelhouse.Application.Deployments.History.Models;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Application.Deployments.History.Queries;

/// <summary>Lists what keeps Wheelhouse from reaching GitHub, per owner.</summary>
public sealed record DeploymentGitHubAccessQuery : IQuery<AppResult<IReadOnlyList<GitHubAccessIssueDto>>>;
