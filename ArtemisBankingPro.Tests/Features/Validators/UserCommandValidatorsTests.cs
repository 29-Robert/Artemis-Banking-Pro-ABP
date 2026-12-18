using ArtemisBankingPro.Application.Features.Users.Commands.ActivateUser;
using ArtemisBankingPro.Application.Features.Users.Commands.ForgotPassword;
using ArtemisBankingPro.Application.Features.Users.Commands.Login;
using ArtemisBankingPro.Application.Features.Users.Commands.ToggleUserStatus;
using ArtemisBankingPro.Application.Features.Users.Commands.UpdateUser;
using FluentValidation.TestHelper;
using Xunit;

namespace ArtemisBankingPro.Tests.Features.Validators
{
    public class UserCommandValidatorsTests
    {
        private static UpdateUserCommand ValidUpdate() => new()
        {
            Id = 1,
            FirstName = "Ana",
            LastName = "Pérez",
            Cedula = "00112345678",
            Email = "ana@test.com",
            Username = "ana",
            Password = null,
            AdditionalAmount = 0
        };

        [Fact]
        public void UpdateUser_WithoutPassword_IsValid()
        {
            new UpdateUserCommandValidator().TestValidate(ValidUpdate()).ShouldNotHaveAnyValidationErrors();
        }

        [Fact]
        public void UpdateUser_WithWeakPassword_HasError()
        {
            var command = ValidUpdate();
            command.Password = "debil";

            new UpdateUserCommandValidator().TestValidate(command).ShouldHaveValidationErrorFor(x => x.Password);
        }

        [Fact]
        public void UpdateUser_WithStrongPassword_IsValid()
        {
            var command = ValidUpdate();
            command.Password = "Clave123!";

            new UpdateUserCommandValidator().TestValidate(command).ShouldNotHaveAnyValidationErrors();
        }

        [Fact]
        public void UpdateUser_InvalidData_HasErrors()
        {
            var command = new UpdateUserCommand { Id = 0, Cedula = "123", Email = "no-es-correo", AdditionalAmount = -1 };

            var result = new UpdateUserCommandValidator().TestValidate(command);
            result.ShouldHaveValidationErrorFor(x => x.Id);
            result.ShouldHaveValidationErrorFor(x => x.FirstName);
            result.ShouldHaveValidationErrorFor(x => x.Cedula);
            result.ShouldHaveValidationErrorFor(x => x.Email);
            result.ShouldHaveValidationErrorFor(x => x.Username);
            result.ShouldHaveValidationErrorFor(x => x.AdditionalAmount);
        }

        [Fact]
        public void Login_EmptyFields_HaveErrors()
        {
            var result = new LoginCommandValidator().TestValidate(new LoginCommand());
            result.ShouldHaveValidationErrorFor(x => x.Username);
            result.ShouldHaveValidationErrorFor(x => x.Password);
        }

        [Fact]
        public void ActivateUser_EmptyToken_HasError()
        {
            new ActivateUserCommandValidator().TestValidate(new ActivateUserCommand()).ShouldHaveValidationErrorFor(x => x.Token);
        }

        [Fact]
        public void ForgotPassword_EmptyUsername_HasError()
        {
            new ForgotPasswordCommandValidator().TestValidate(new ForgotPasswordCommand()).ShouldHaveValidationErrorFor(x => x.Username);
        }

        [Fact]
        public void ToggleUserStatus_InvalidUserId_HasError()
        {
            new ToggleUserStatusCommandValidator().TestValidate(new ToggleUserStatusCommand { UserId = 0 }).ShouldHaveValidationErrorFor(x => x.UserId);
        }
    }
}
