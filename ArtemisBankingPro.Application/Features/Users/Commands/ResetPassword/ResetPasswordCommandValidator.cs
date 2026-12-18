using ArtemisBankingPro.Application.Validators;
using FluentValidation;

namespace ArtemisBankingPro.Application.Features.Users.Commands.ResetPassword
{
    public class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
    {
        public ResetPasswordCommandValidator()
        {
            RuleFor(x => x.Token)
                .NotEmpty().WithMessage("El token es requerido.");

            RuleFor(x => x.NewPassword)
                .NotEmpty().WithMessage("La contraseña es requerida.")
                .StrongPassword();

            RuleFor(x => x.ConfirmPassword)
                .NotEmpty().WithMessage("La confirmación de contraseña es requerida.")
                .Equal(x => x.NewPassword).WithMessage("La contraseña y la confirmación no coinciden.");
        }
    }
}
