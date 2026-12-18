using FluentValidation;
using ArtemisBankingPro.Application.Validators;

namespace ArtemisBankingPro.Application.Features.Users.Queries.GetCommerceUsers
{
    public class GetCommerceUsersQueryValidator : AbstractValidator<GetCommerceUsersQuery>
    {
        public GetCommerceUsersQueryValidator()
        {
            RuleFor(x => x.Page).PageNumber();
            RuleFor(x => x.PageSize).PageSize();
        }
    }
}
