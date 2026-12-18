using FluentValidation;
using ArtemisBankingPro.Application.Validators;

namespace ArtemisBankingPro.Application.Features.Accounts.Queries
{
    public class GetStatementQueryValidator : AbstractValidator<GetStatementQuery>
    {
        public GetStatementQueryValidator()
        {
            RuleFor(x => x.Page).PageNumber();
            RuleFor(x => x.PageSize).PageSize();

            RuleFor(x => x.AccountNumber)
                .AccountNumber();
        }
    }
}
