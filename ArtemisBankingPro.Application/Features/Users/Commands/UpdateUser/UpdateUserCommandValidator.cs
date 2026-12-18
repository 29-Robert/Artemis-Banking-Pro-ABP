using FluentValidation;
using ArtemisBankingPro.Application.Validators;

namespace ArtemisBankingPro.Application.Features.Users.Commands.UpdateUser
{
    public class UpdateUserCommandValidator : AbstractValidator<UpdateUserCommand>
    {
        public UpdateUserCommandValidator()
        {
            RuleFor(x => x.Id)
                .GreaterThan(0).WithMessage("El usuario es inválido.");

            RuleFor(x => x.FirstName)
                .NotEmpty().WithMessage("El nombre es requerido.")
                .MaximumLength(100).WithMessage("El nombre no puede exceder los 100 caracteres.");

            RuleFor(x => x.LastName)
                .NotEmpty().WithMessage("El apellido es requerido.");

            RuleFor(x => x.Cedula)
                .NotEmpty().WithMessage("La cédula es requerida.")
                .Length(11).WithMessage("La cédula debe tener exactamente 11 dígitos.");

            RuleFor(x => x.Email)
                .NotEmpty().WithMessage("El correo es requerido.")
                .EmailAddress().WithMessage("Debe ser una dirección de correo válida.");

            RuleFor(x => x.Username)
                .NotEmpty().WithMessage("El nombre de usuario es requerido.");

            // La contraseña es opcional al editar: solo se valida si se envía.
            RuleFor(x => x.Password)
                .StrongPassword()
                .When(x => !string.IsNullOrEmpty(x.Password));

            RuleFor(x => x.AdditionalAmount)
                .GreaterThanOrEqualTo(0).WithMessage("El monto adicional no puede ser negativo.");
        }
    }
}
