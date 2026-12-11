using FluentValidation;
using Wheelhouse.Application.Inventory.Extensions;
using Wheelhouse.Domain.Servers.Entities;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

namespace Wheelhouse.Application.Servers.Validators;

/// <summary>Validates a server row before the repository writes it; the SDK repository runs it on every create and update.</summary>
public sealed class ServerEntityValidator : AbstractValidator<ServerEntity>
{
    /// <summary>Configures the rules a stored server holds: the ones its creation request states for its own fields.</summary>
    public ServerEntityValidator()
    {
        RuleFor(x => x.Slug).MustBeNameSlug();
        RuleFor(x => x.Name).MustBeDisplayName();
        RuleFor(x => x.Provider).IsInEnum();
        RuleFor(x => x.Host).MustMatch(FormatPatternConstants.NetworkHost, "a host name or address");
        RuleFor(x => x.Region).MustMatch(FormatPatternConstants.RegionCode, "a region such as hel1");
        RuleFor(x => x.SshUser).MustMatch(FormatPatternConstants.UnixUserName, "a lowercase user name");
        RuleFor(x => x.SshPort).InclusiveBetween(1, 65535);
    }
}
