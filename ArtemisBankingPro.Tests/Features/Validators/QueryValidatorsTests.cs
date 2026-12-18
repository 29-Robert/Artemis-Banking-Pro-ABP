using ArtemisBankingPro.Application.Features.Accounts.Commands;
using ArtemisBankingPro.Application.Features.Accounts.Queries;
using ArtemisBankingPro.Application.Features.Commerces.Queries;
using ArtemisBankingPro.Application.Features.HermesPay.Queries;
using ArtemisBankingPro.Application.Features.Users.Queries.GetAllUsers;
using FluentValidation.TestHelper;
using Xunit;

namespace ArtemisBankingPro.Tests.Features.Validators
{
    public class QueryValidatorsTests
    {
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Administrador")]
        [InlineData("Cajero")]
        [InlineData("Cliente")]
        public void GetAllUsers_ValidRoleFilter_IsValid(string? role)
        {
            new GetAllUsersQueryValidator().TestValidate(new GetAllUsersQuery { RoleFilter = role, Page = 1, PageSize = 20 })
                .ShouldNotHaveAnyValidationErrors();
        }

        [Fact]
        public void GetAllUsers_UnknownRoleAndBadPaging_HaveErrors()
        {
            var result = new GetAllUsersQueryValidator().TestValidate(new GetAllUsersQuery { RoleFilter = "Comercio", Page = 0, PageSize = 500 });
            result.ShouldHaveValidationErrorFor(x => x.RoleFilter);
            result.ShouldHaveValidationErrorFor(x => x.Page);
            result.ShouldHaveValidationErrorFor(x => x.PageSize);
        }

        [Fact]
        public void GetPagedCommerces_LimitOutOfRange_HasError()
        {
            new GetPagedCommercesQueryValidator().TestValidate(new GetPagedCommercesQuery { Page = 1, Limit = 0 })
                .ShouldHaveValidationErrorFor(x => x.Limit);
        }

        [Theory]
        [InlineData("")]
        [InlineData("12345")]
        [InlineData("12345678A")]
        public void GetStatement_InvalidAccountNumber_HasError(string accountNumber)
        {
            new GetStatementQueryValidator().TestValidate(new GetStatementQuery { AccountNumber = accountNumber })
                .ShouldHaveValidationErrorFor(x => x.AccountNumber);
        }

        [Fact]
        public void GetStatement_ValidQuery_IsValid()
        {
            new GetStatementQueryValidator().TestValidate(new GetStatementQuery { AccountNumber = "123456789", Page = 1, PageSize = 20 })
                .ShouldNotHaveAnyValidationErrors();
        }

        [Fact]
        public void GetTransactions_InvalidCommerce_HasError()
        {
            new GetTransactionsQueryValidator().TestValidate(new GetTransactionsQuery { CommerceId = 0 })
                .ShouldHaveValidationErrorFor(x => x.CommerceId);
        }

        [Fact]
        public void CreateSecondaryAccount_NegativeBalance_HasError()
        {
            var result = new CreateSecondaryAccountCommandValidator().TestValidate(new CreateSecondaryAccountCommand { InitialBalance = -1 });
            result.ShouldHaveValidationErrorFor(x => x.InitialBalance);
            result.ShouldHaveValidationErrorFor(x => x.ClientCedula);
        }
    }
}
