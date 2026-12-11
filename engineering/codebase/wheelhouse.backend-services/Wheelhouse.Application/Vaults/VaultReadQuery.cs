using System.Text.Json;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Application.Vaults;

/// <summary>Reads vault metadata.</summary>
public sealed record VaultReadQuery(VaultResource Resource, string? Vault = null, string? Namespace = null)
    : IQuery<AppResult<JsonElement>>;
