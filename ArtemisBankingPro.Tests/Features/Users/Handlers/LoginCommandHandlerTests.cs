using ArtemisBankingPro.Application.DTOs.Users;
using ArtemisBankingPro.Application.Features.Users.Commands.Login;
using ArtemisBankingPro.Application.Interfaces.Repositories;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Domain.Entities;
using FluentAssertions;
using Moq;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ArtemisBankingPro.Tests.Features.Users.Handlers
{
    public class LoginCommandHandlerTests
    {
        private readonly Mock<IIdentityService> _identityMock;
        private readonly Mock<IJwtService> _jwtServiceMock;
        private readonly LoginCommandHandler _handler;

        public LoginCommandHandlerTests()
        {
            _identityMock = new Mock<IIdentityService>();
            _jwtServiceMock = new Mock<IJwtService>();
            _handler = new LoginCommandHandler(_identityMock.Object, _jwtServiceMock.Object);
        }

        [Fact]
        public async Task Handle_ValidCredentialsActiveUser_ReturnsDtoWithTokenAndClaims()
        {
            var command = new LoginCommand { Username = "active_admin", Password = "123Password!" };

            var user = new User
            {
                Id = 1,
                Username = "active_admin",
                Email = "admin@artemis.com",
                RoleId = 1,
                IsActive = true
            };

            _identityMock.Setup(i => i.CheckCredentialsAsync("active_admin", command.Password)).ReturnsAsync(new CredentialCheck(CredentialStatus.Valid, user));
            _jwtServiceMock.Setup(j => j.GenerateToken(user)).Returns("mock_token_abc");

            var result = await _handler.Handle(command, CancellationToken.None);

            result.Should().NotBeNull();
            result.Token.Should().Be("mock_token_abc");
            result.UserId.Should().Be("1");
            result.UserName.Should().Be("active_admin");
            result.Email.Should().Be("admin@artemis.com");
            result.Role.Should().Be("Administrador");
            result.CommerceId.Should().BeNull();
        }

        [Fact]
        public async Task Handle_ValidCommerceUser_ReturnsTokenWithCommerceId()
        {
            var command = new LoginCommand { Username = "commerce_user", Password = "123Password!" };

            var user = new User
            {
                Id = 2,
                Username = "commerce_user",
                Email = "comm@artemis.com",
                RoleId = 4,
                CommerceId = 10,
                IsActive = true
            };

            _identityMock.Setup(i => i.CheckCredentialsAsync("commerce_user", command.Password)).ReturnsAsync(new CredentialCheck(CredentialStatus.Valid, user));
            _jwtServiceMock.Setup(j => j.GenerateToken(user)).Returns("mock_token_comm");

            var result = await _handler.Handle(command, CancellationToken.None);

            result.Should().NotBeNull();
            result.Token.Should().Be("mock_token_comm");
            result.Role.Should().Be("Comercio");
            result.CommerceId.Should().Be(10);
        }

        [Fact]
        public async Task Handle_NonExistentUser_ThrowsUnauthorizedAccessException()
        {
            var command = new LoginCommand { Username = "nonexistent", Password = "password" };
            _identityMock.Setup(i => i.CheckCredentialsAsync("nonexistent", command.Password)).ReturnsAsync(new CredentialCheck(CredentialStatus.Invalid));

            Func<Task> act = async () => await _handler.Handle(command, CancellationToken.None);

            await act.Should().ThrowAsync<UnauthorizedAccessException>()
                .WithMessage("Credenciales inválidas.");
        }

        [Theory]
        [InlineData(CredentialStatus.Invalid, "Credenciales inválidas.")]
        [InlineData(CredentialStatus.Inactive, "Su cuenta se encuentra inactiva. Debe activar su cuenta antes de iniciar sesión.")]
        [InlineData(CredentialStatus.LockedOut, "Su cuenta está bloqueada temporalmente por varios intentos fallidos. Intente de nuevo en unos minutos.")]
        public async Task Handle_RejectedCredentials_ThrowsUnauthorized_AndGeneratesNoToken(CredentialStatus status, string message)
        {
            var command = new LoginCommand { Username = "active_admin", Password = "123Password!" };
            _identityMock.Setup(i => i.CheckCredentialsAsync("active_admin", command.Password)).ReturnsAsync(new CredentialCheck(status));

            Func<Task> act = async () => await _handler.Handle(command, CancellationToken.None);

            await act.Should().ThrowAsync<UnauthorizedAccessException>().WithMessage(message);
            _jwtServiceMock.Verify(j => j.GenerateToken(It.IsAny<User>()), Times.Never);
        }

        [Fact]
        public async Task Handle_UnauthorizedRole_ThrowsForbiddenAccessException()
        {
            var command = new LoginCommand { Username = "client_user", Password = "123Password!" };

            var user = new User
            {
                Username = "client_user",
                RoleId = 3,
                IsActive = true
            };

            _identityMock.Setup(i => i.CheckCredentialsAsync("client_user", command.Password)).ReturnsAsync(new CredentialCheck(CredentialStatus.Valid, user));

            Func<Task> act = async () => await _handler.Handle(command, CancellationToken.None);

            await act.Should().ThrowAsync<ArtemisBankingPro.Application.Exceptions.ForbiddenAccessException>()
                .WithMessage("Acceso denegado. No tiene permisos para utilizar este recurso.");
        }
    }
}
