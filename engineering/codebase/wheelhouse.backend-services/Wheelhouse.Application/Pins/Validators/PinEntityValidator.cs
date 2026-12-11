using FluentValidation;
using Wheelhouse.Domain.Pins.Entities;

namespace Wheelhouse.Application.Pins.Validators;

/// <summary>Validates a pin row before the repository writes it; the SDK repository runs it on every create and update.</summary>
public sealed class PinEntityValidator : AbstractValidator<PinEntity>
{
    /// <summary>Configures the rules a stored pin holds: its kind is one the app knows.</summary>
    public PinEntityValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
    }
}
