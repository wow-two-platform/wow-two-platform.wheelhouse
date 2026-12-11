using Wheelhouse.Infrastructure.Servers.Mappers;
using Wheelhouse.Application;
using Wheelhouse.Application.Abstractions;
using Wheelhouse.Application.Servers.Commands;
using Wheelhouse.Application.Servers.Models;
using Wheelhouse.Domain.Servers.Entities;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Infrastructure.Servers.CommandHandlers;

/// <summary>Handles <see cref="ServerCreateCommand"/>; the server reaches nothing until its SSH identity and pinned
/// host key are on the control host. Its public address waits for enrollment or host upkeep to record it.</summary>
public sealed class ServerCreateCommandHandler(IServersRepository servers)
    : ICommandHandler<ServerCreateCommand, AppResult<ServerDto>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<ServerDto>> HandleAsync(ServerCreateCommand request, CancellationToken cancellationToken)
    {
        if (await servers.GetBySlugAsync(request.Slug, cancellationToken) is not null)
            return AppResult<ServerDto>.Fail(AppErrorFactory.Conflict($"A server is already named '{request.Slug}'."));

        if ((await servers.CreateAsync(new ServerEntity
        {
            Id = Guid.CreateVersion7(),
            Slug = request.Slug,
            Name = request.Name.Trim(),
            Provider = request.Provider,
            Host = request.Host,
            Region = request.Region,
            SshUser = request.SshUser,
            SshPort = request.SshPort,
            Ingress = request.Ingress with { PublicAddress = null },
            ConsoleUrl = string.IsNullOrWhiteSpace(request.ConsoleUrl) ? null : request.ConsoleUrl.Trim(),
        }, cancellationToken)).IsFailure(out var error, out var server))
            return AppResult<ServerDto>.Fail(error);
        return AppResult<ServerDto>.Ok(ServerMapper.Map(server));
    }
}
