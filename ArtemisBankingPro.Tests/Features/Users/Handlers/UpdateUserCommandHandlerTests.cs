using ArtemisBankingPro.Application.Features.Users.Commands.UpdateUser;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ArtemisBankingPro.Tests.Features.Users.Handlers
{
    public class UpdateUserCommandHandlerTests
    {
        private readonly Mock<IGenericRepository<User>> _userRepositoryMock;
        private readonly Mock<ISavingsAccountService> _savingsAccountServiceMock;
        private readonly Mock<IIdentityService> _identityMock = new();
        private readonly UpdateUserCommandHandler _handler;

        public UpdateUserCommandHandlerTests()
        {
            _userRepositoryMock = new Mock<IGenericRepository<User>>();
            _savingsAccountServiceMock = new Mock<ISavingsAccountService>();

            _handler = new UpdateUserCommandHandler(
                _userRepositoryMock.Object,
                _identityMock.Object,
                _savingsAccountServiceMock.Object
            );
        }

        [Fact]
        public async Task Handle_UserNotFound_ThrowsException()
        {
            _userRepositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync((User)null);
            var command = new UpdateUserCommand { Id = 1 };

            var ex = await Assert.ThrowsAnyAsync<Exception>(() => _handler.Handle(command, CancellationToken.None));
            Assert.Contains("El usuario no fue encontrado", ex.Message);
        }

        [Fact]
        public async Task Handle_ValidUpdate_UpdatesUserExceptRole()
        {
            var targetUser = new User { Id = 1, RoleId = 1, PasswordHash = "hash", FirstName = "Old", Email = "old@test.com" };
            _userRepositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(targetUser);
            _userRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<User> { targetUser });

            var command = new UpdateUserCommand { Id = 1, FirstName = "New", Email = "new@test.com" };

            await _handler.Handle(command, CancellationToken.None);

            Assert.Equal("New", targetUser.FirstName);
            Assert.Equal("new@test.com", targetUser.Email);
            Assert.Equal(1, targetUser.RoleId); // El rol no debe cambiar
            _identityMock.Verify(i => i.UpdateAsync(targetUser, command.Password), Times.Once); // sin contraseña, Identity conserva la actual
        }

        [Fact]
        public async Task Handle_UserNotFound_ThrowsKeyNotFoundException()
        {
            _userRepositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync((User)null);

            await Assert.ThrowsAsync<KeyNotFoundException>(() => _handler.Handle(new UpdateUserCommand { Id = 1 }, CancellationToken.None));
        }

        [Fact]
        public async Task Handle_EmailUsedByAnotherUser_ThrowsConflictException()
        {
            var targetUser = new User { Id = 1, Username = "uno", Email = "uno@test.com", Cedula = "001" };
            var otherUser = new User { Id = 2, Username = "dos", Email = "dos@test.com", Cedula = "002" };
            _userRepositoryMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(targetUser);
            _userRepositoryMock.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<User> { targetUser, otherUser });

            var command = new UpdateUserCommand { Id = 1, Username = "uno", Email = "dos@test.com", Cedula = "001" };

            await Assert.ThrowsAsync<ArtemisBankingPro.Application.Exceptions.ConflictException>(() => _handler.Handle(command, CancellationToken.None));
            Assert.Equal("uno@test.com", targetUser.Email);
            _identityMock.Verify(i => i.UpdateAsync(It.IsAny<User>(), It.IsAny<string>()), Times.Never);
        }
    }
}
