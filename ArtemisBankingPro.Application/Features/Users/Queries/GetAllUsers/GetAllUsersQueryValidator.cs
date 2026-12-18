using FluentValidation;
using ArtemisBankingPro.Application.Validators;

namespace ArtemisBankingPro.Application.Features.Users.Queries.GetAllUsers
{
    public class GetAllUsersQueryValidator : AbstractValidator<GetAllUsersQuery>
    {
        public GetAllUsersQueryValidator()
        {
            RuleFor(x => x.Page).PageNumber();
            RuleFor(x => x.PageSize).PageSize();

            RuleFor(x => x.RoleFilter)
                .Must(r => string.IsNullOrEmpty(r) || r is "Administrador" or "Cajero" or "Cliente")
                .WithMessage("El filtro de rol debe ser Administrador, Cajero o Cliente.");
        }
    }
}
