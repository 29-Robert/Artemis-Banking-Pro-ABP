using FluentValidation;

namespace ArtemisBankingPro.Application.Features.Users.Commands.ActivateUser
{
    public class ActivateUserCommandValidator : AbstractValidator<ActivateUserCommand>
    {
        public ActivateUserCommandValidator()
        {
            RuleFor(x => x.Token)
                .NotEmpty().WithMessage("El token es requerido.");
        }
    }
}
