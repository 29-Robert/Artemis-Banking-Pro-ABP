using ArtemisBankingPro.Application.Features.Users.Commands.ResetPassword;
using FluentValidation.TestHelper;
using Xunit;

namespace ArtemisBankingPro.Tests.Features.Users.Validators
{
    public class ResetPasswordCommandValidatorTests
    {
        private readonly ResetPasswordCommandValidator _validator = new();

        [Fact]
        public void Valid_Command_HasNoErrors()
        {
            var command = new ResetPasswordCommand { UserId = 1, Token = "tok", NewPassword = "Clave123!", ConfirmPassword = "Clave123!" };

            _validator.TestValidate(command).ShouldNotHaveAnyValidationErrors();
        }

        [Fact]
        public void Passwords_That_Do_Not_Match_HaveError()
        {
            var command = new ResetPasswordCommand { Token = "tok", NewPassword = "Clave123!", ConfirmPassword = "Otra123!" };

            _validator.TestValidate(command).ShouldHaveValidationErrorFor(x => x.ConfirmPassword);
        }

        [Fact]
        public void Missing_Token_And_Confirmation_HaveErrors()
        {
            var command = new ResetPasswordCommand { NewPassword = "Clave123!" };

            var result = _validator.TestValidate(command);
            result.ShouldHaveValidationErrorFor(x => x.Token);
            result.ShouldHaveValidationErrorFor(x => x.ConfirmPassword);
        }

        [Theory]
        [InlineData("corta")]
        [InlineData("sinmayuscula1!")]
        [InlineData("SinNumero!")]
        [InlineData("SinEspecial1")]
        public void Weak_Password_HasError(string password)
        {
            var command = new ResetPasswordCommand { Token = "tok", NewPassword = password, ConfirmPassword = password };

            _validator.TestValidate(command).ShouldHaveValidationErrorFor(x => x.NewPassword);
        }
    }
}
