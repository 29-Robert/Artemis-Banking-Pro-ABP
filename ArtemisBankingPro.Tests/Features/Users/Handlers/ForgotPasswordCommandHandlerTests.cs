using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Application.Features.Users.Commands.ForgotPassword;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ArtemisBankingPro.Tests.Features.Users.Handlers
{
    public class ForgotPasswordCommandHandlerTests
    {
        private readonly Mock<IGenericRepository<User>> _userRepositoryMock;
        private readonly Mock<IIdentityService> _identityMock;
        private readonly Mock<IEmailService> _emailServiceMock;
        private readonly ForgotPasswordCommandHandler _handler;

        public ForgotPasswordCommandHandlerTests()
        {
            _userRepositoryMock = new Mock<IGenericRepository<User>>();
            _identityMock = new Mock<IIdentityService>();
            _emailServiceMock = new Mock<IEmailService>();
            _identityMock.Setup(i => i.SetActiveAsync(It.IsAny<User>(), It.IsAny<bool>())).Callback<User, bool>((u, active) => u.IsActive = active).Returns(Task.CompletedTask);
            _identityMock.Setup(i => i.GeneratePasswordResetTokenAsync(It.IsAny<User>())).ReturnsAsync("token-de-reset");

            _handler = new ForgotPasswordCommandHandler(
                _userRepositoryMock.Object,
                _identityMock.Object,
                _emailServiceMock.Object
            );
        }

        [Fact]
        public async Task Handle_UserNotFound_ThrowsException()
        {
            // Arrange
            _userRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<User>());
            var command = new ForgotPasswordCommand { Username = "unknown" };

            // Act & Assert
            await Assert.ThrowsAnyAsync<Exception>(() => _handler.Handle(command, CancellationToken.None));
        }

        [Fact]
        public async Task Handle_UserFound_GeneratesTokenAndSendsEmail()
        {
            // Arrange
            var user = new User { Id = 1, Username = "test", Email = "test@test.com", IsActive = true };
            _userRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<User> { user });
            var command = new ForgotPasswordCommand { Username = "test" };

            // Act
            await _handler.Handle(command, CancellationToken.None);

            // Assert
            Assert.False(user.IsActive); // Should be deactivated temporarily
            _identityMock.Verify(i => i.GeneratePasswordResetTokenAsync(user), Times.Once);
            _emailServiceMock.Verify(s => s.SendPasswordResetEmailAsync("test@test.com", "token-de-reset", It.IsAny<string>()), Times.Once);
        }

        [Fact]
        public async Task Handle_FromApi_ComercioUser_GeneratesToken()
        {
            // La API debe permitir el reset a usuarios Comercio
            var user = new User { Id = 4, Username = "comercio", Email = "c@test.com", RoleId = (int)Roles.Comercio, IsActive = true };
            _userRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<User> { user });

            await _handler.Handle(new ForgotPasswordCommand { Username = "comercio", FromApi = true }, CancellationToken.None);

            Assert.False(user.IsActive);
            _identityMock.Verify(i => i.GeneratePasswordResetTokenAsync(user), Times.Once);
        }

        [Fact]
        public async Task Handle_FromWebApp_ComercioUser_IsRejected()
        {
            var user = new User { Id = 4, Username = "comercio", Email = "c@test.com", RoleId = (int)Roles.Comercio, IsActive = true };
            _userRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<User> { user });

            await Assert.ThrowsAsync<BusinessException>(() => _handler.Handle(new ForgotPasswordCommand { Username = "comercio" }, CancellationToken.None));
            Assert.True(user.IsActive);
        }

        [Fact]
        public async Task Handle_FromApi_ClienteUser_IsRejected()
        {
            // Cliente y Cajero no son usuarios de la API
            var user = new User { Id = 3, Username = "cliente", Email = "cl@test.com", RoleId = (int)Roles.Cliente, IsActive = true };
            _userRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<User> { user });

            await Assert.ThrowsAsync<BusinessException>(() => _handler.Handle(new ForgotPasswordCommand { Username = "cliente", FromApi = true }, CancellationToken.None));
            Assert.True(user.IsActive);
        }
    }
}
