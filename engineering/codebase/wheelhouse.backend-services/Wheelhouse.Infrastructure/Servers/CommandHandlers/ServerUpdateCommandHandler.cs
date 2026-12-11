using Wheelhouse.Infrastructure.Servers.Mappers;
using Wheelhouse.Application;
using Wheelhouse.Application.Abstractions;
using Wheelhouse.Application.Servers.Commands;
using Wheelhouse.Application.Servers.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Infrastructure.Servers.CommandHandlers;

/// <summary>Handles <see cref="ServerUpdateCommand"/>; a host that changes keeps failing its pinned host key until
/// the owner replaces the pin. The public address stays what enrollment or host upkeep recorded.</summary>
public sealed class ServerUpdateCommandHandler(IServersRepository servers)
    : ICommandHandler<ServerUpdateCommand, AppResult<ServerDto>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<ServerDto>> HandleAsync(ServerUpdateCommand request, CancellationToken cancellationToken)
    {
        var server = await servers.GetBySlugAsync(request.Slug, cancellationToken);
        if (server is null)
            return AppResult<ServerDto>.Fail(AppErrorFactory.NotFound($"Server '{request.Slug}' was not found."));

        server.Name = request.Name.Trim();
        server.Provider = request.Provider;
        server.Host = request.Host;
        server.Region = request.Region;
        server.SshUser = request.SshUser;
        server.SshPort = request.SshPort;
        server.Ingress = request.Ingress with { PublicAddress = server.Ingress.PublicAddress };
        server.ConsoleUrl = string.IsNullOrWhiteSpace(request.ConsoleUrl) ? null : request.ConsoleUrl.Trim();
        if (await servers.UpdateAsync(server, cancellationToken) is Result.Failure updateFailed)
            return AppResult<ServerDto>.Fail(updateFailed.Error);
        return AppResult<ServerDto>.Ok(ServerMapper.Map(server));
    }
}
