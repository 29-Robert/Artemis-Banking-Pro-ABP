using FluentValidation;
using ArtemisBankingPro.Application.Validators;

namespace ArtemisBankingPro.Application.Features.Commerces.Queries
{
    public class GetPagedCommercesQueryValidator : AbstractValidator<GetPagedCommercesQuery>
    {
        public GetPagedCommercesQueryValidator()
        {
            RuleFor(x => x.Page).PageNumber();
            RuleFor(x => x.Limit).PageSize();
        }
    }
}
