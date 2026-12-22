using ArtemisBankingPro.Application.Interfaces.Services;
using System.Collections.Generic;
using ArtemisBankingPro.Application.Features.Users.Commands.ToggleUserStatus;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using Moq;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ArtemisBankingPro.Tests.Features.Users.Handlers
{
    public class ToggleUserStatusCommandHandlerTests
    {
        private readonly Mock<IGenericRepository<User>> _userRepositoryMock;
        private readonly Mock<IIdentityService> _identityMock = new();
        private readonly ToggleUserStatusCommandHandler _handler;

        public ToggleUserStatusCommandHandlerTests()
        {
            _userRepositoryMock = new Mock<IGenericRepository<User>>();
            _handler = new ToggleUserStatusCommandHandler(_userRepositoryMock.Object, _identityMock.Object);
            _identityMock.Setup(i => i.SetActiveAsync(It.IsAny<User>(), It.IsAny<bool>())).Callback<User, bool>((u, active) => u.IsActive = active).Returns(Task.CompletedTask);
        }

        [Fact]
        public async Task Handle_UserExists_TogglesStatus()
        {
            // Arrange
            var user = new User { Id = 1, IsActive = true };
            _userRepositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(user);

            var command = new ToggleUserStatusCommand { UserId = 1 };

            // Act
            await _handler.Handle(command, CancellationToken.None);

            // Assert
            Assert.False(user.IsActive); // Toggled from true to false
            _identityMock.Verify(i => i.SetActiveAsync(user, false), Times.Once);
        }

        [Fact]
        public async Task Handle_UserNotFound_ThrowsException()
        {
            // Arrange
            _userRepositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((User)null);
            var command = new ToggleUserStatusCommand { UserId = 99 };

            // Act & Assert
            var ex = await Assert.ThrowsAnyAsync<Exception>(() => _handler.Handle(command, CancellationToken.None));
            Assert.Contains("no encontrado", ex.Message);
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(true, true)]
        [InlineData(false, true)]
        public async Task Handle_WithExplicitStatus_SetsThatStatus(bool initial, bool requested)
        {
            // La API envía "status" en el body: se asigna tal cual, no se invierte
            var user = new User { Id = 1, IsActive = initial };
            _userRepositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(user);

            var result = await _handler.Handle(new ToggleUserStatusCommand { UserId = 1, Status = requested }, CancellationToken.None);

            Assert.Equal(requested, user.IsActive);
            Assert.Equal(requested, result);
        }

        [Fact]
        public async Task Handle_UserNotFound_ThrowsKeyNotFoundException()
        {
            _userRepositoryMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((User)null);

            await Assert.ThrowsAsync<KeyNotFoundException>(() => _handler.Handle(new ToggleUserStatusCommand { UserId = 99 }, CancellationToken.None));
        }
    }
}
