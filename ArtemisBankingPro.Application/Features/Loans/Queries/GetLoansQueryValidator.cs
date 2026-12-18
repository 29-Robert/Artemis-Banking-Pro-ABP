using FluentValidation;
using ArtemisBankingPro.Application.Validators;

namespace ArtemisBankingPro.Application.Features.Loans.Queries
{
    public class GetLoansQueryValidator : AbstractValidator<GetLoansQuery>
    {
        public GetLoansQueryValidator()
        {
            RuleFor(x => x.PageNumber).PageNumber();
            RuleFor(x => x.PageSize).PageSize();
        }
    }
}
