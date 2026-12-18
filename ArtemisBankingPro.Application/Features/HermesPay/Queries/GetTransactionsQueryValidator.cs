using FluentValidation;
using ArtemisBankingPro.Application.Validators;

namespace ArtemisBankingPro.Application.Features.HermesPay.Queries
{
    public class GetTransactionsQueryValidator : AbstractValidator<GetTransactionsQuery>
    {
        public GetTransactionsQueryValidator()
        {
            RuleFor(x => x.Page).PageNumber();
            RuleFor(x => x.Limit).PageSize();

            RuleFor(x => x.CommerceId)
                .GreaterThan(0).WithMessage("El comercio es inválido.");
        }
    }
}
