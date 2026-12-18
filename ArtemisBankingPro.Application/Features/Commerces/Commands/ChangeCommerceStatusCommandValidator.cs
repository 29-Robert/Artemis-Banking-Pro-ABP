using FluentValidation;

namespace ArtemisBankingPro.Application.Features.Commerces.Commands
{
    public class ChangeCommerceStatusCommandValidator : AbstractValidator<ChangeCommerceStatusCommand>
    {
        public ChangeCommerceStatusCommandValidator()
        {
            RuleFor(x => x.Id)
                .GreaterThan(0).WithMessage("El comercio es inválido.");
        }
    }
}
