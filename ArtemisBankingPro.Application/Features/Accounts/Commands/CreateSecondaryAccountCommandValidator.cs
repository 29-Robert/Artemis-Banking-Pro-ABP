using FluentValidation;

namespace ArtemisBankingPro.Application.Features.Accounts.Commands
{
    public class CreateSecondaryAccountCommandValidator : AbstractValidator<CreateSecondaryAccountCommand>
    {
        public CreateSecondaryAccountCommandValidator()
        {
            RuleFor(x => x.ClientCedula)
                .NotEmpty().WithMessage("La cédula del cliente es requerida.");

            RuleFor(x => x.InitialBalance)
                .GreaterThanOrEqualTo(0).WithMessage("El balance inicial no puede ser negativo.");
        }
    }
}
