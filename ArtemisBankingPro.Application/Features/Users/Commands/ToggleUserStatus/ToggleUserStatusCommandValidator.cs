using FluentValidation;

namespace ArtemisBankingPro.Application.Features.Users.Commands.ToggleUserStatus
{
    public class ToggleUserStatusCommandValidator : AbstractValidator<ToggleUserStatusCommand>
    {
        public ToggleUserStatusCommandValidator()
        {
            RuleFor(x => x.UserId)
                .GreaterThan(0).WithMessage("El usuario es inválido.");
        }
    }
}
