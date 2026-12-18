using FluentValidation;
using ArtemisBankingPro.Application.Validators;

namespace ArtemisBankingPro.Application.Features.Accounts.Commands
{
    public class CancelSecondaryAccountCommandValidator : AbstractValidator<CancelSecondaryAccountCommand>
    {
        public CancelSecondaryAccountCommandValidator()
        {
            RuleFor(x => x.AccountNumber)
                .AccountNumber();
        }
    }
}
