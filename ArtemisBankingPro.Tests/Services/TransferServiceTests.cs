using ArtemisBankingPro.Application.DTOs.Account;
using ArtemisBankingPro.Application.DTOs.Transactions;
using ArtemisBankingPro.Application.Interfaces.Repositories;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Application.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using System;
using System.Threading.Tasks;
using Xunit;

namespace ArtemisBankingPro.Tests.Services
{
    public class TransferServiceTests
    {
        private readonly Mock<ISavingsAccountRepository> _mockAccountRepo;
        private readonly Mock<ITransactionRepository> _mockTransactionRepo;
        private readonly Mock<IEmailService> _mockEmailService;
        private readonly Mock<IUnitOfWork> _mockUnitOfWork;
        private readonly Mock<IUserRepository> _mockUserRepo;
        private readonly TransactionService _service;

        public TransferServiceTests()
        {
            _mockAccountRepo = new Mock<ISavingsAccountRepository>();
            _mockTransactionRepo = new Mock<ITransactionRepository>();
            _mockEmailService = new Mock<IEmailService>();
            _mockUnitOfWork = new Mock<IUnitOfWork>();
            _mockUserRepo = new Mock<IUserRepository>();

            _service = new TransactionService(
                _mockAccountRepo.Object,
                _mockTransactionRepo.Object,
                _mockEmailService.Object,
                _mockUnitOfWork.Object,
                _mockUserRepo.Object
            );
        }

        [Fact]
        public async Task OwnAccountTransferAsync_ShouldTransferBalance_WhenValid()
        {
            // Arrange
            var clientId = "10";
            var dto = new OwnAccountTransferDto
            {
                SourceAccountNumber = "10001",
                DestinationAccountNumber = "10002",
                Amount = 300.50m
            };

            var srcAcc = new SavingsAccount
            {
                Id = 1,
                AccountNumber = "10001",
                Balance = 1000m,
                BlockedAmount = 0m,
                Status = AccountStatus.Activa,
                UserId = 10
            };

            var destAcc = new SavingsAccount
            {
                Id = 2,
                AccountNumber = "10002",
                Balance = 200m,
                BlockedAmount = 0m,
                Status = AccountStatus.Activa,
                UserId = 10
            };

            _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync("10001")).ReturnsAsync(srcAcc);
            _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync("10002")).ReturnsAsync(destAcc);
            _mockAccountRepo.Setup(r => r.CountActiveAccountsByClientIdAsync(10)).ReturnsAsync(2);
            _mockUserRepo.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new User { Id = 10, IsActive = true, Email = "src@artemis.com" });

            // Act
            var result = await _service.OwnAccountTransferAsync(dto, clientId);

            // Assert
            result.Should().NotBeNull();
            result.IsSuccess.Should().BeTrue();
            srcAcc.Balance.Should().Be(699.50m);
            destAcc.Balance.Should().Be(500.50m);

            _mockAccountRepo.Verify(r => r.UpdateAsync(srcAcc), Times.Once);
            _mockAccountRepo.Verify(r => r.UpdateAsync(destAcc), Times.Once);
            _mockUnitOfWork.Verify(u => u.BeginTransactionAsync(), Times.Once);
            _mockUnitOfWork.Verify(u => u.CommitAsync(), Times.Once);
        }

        [Fact]
        public async Task OwnAccountTransferAsync_ShouldFail_WhenSourceAndDestinationAreSame()
        {
            // Arrange
            var clientId = "10";
            var dto = new OwnAccountTransferDto
            {
                SourceAccountNumber = "10001",
                DestinationAccountNumber = "10001", // same
                Amount = 100m
            };

            // Act
            var result = await _service.OwnAccountTransferAsync(dto, clientId);

            // Assert
            result.Should().NotBeNull();
            result.IsSuccess.Should().BeFalse();
            result.Message.Should().Contain("origen y la cuenta de destino no pueden ser la misma");

            _mockUnitOfWork.Verify(u => u.BeginTransactionAsync(), Times.Never);
            _mockUnitOfWork.Verify(u => u.CommitAsync(), Times.Never);
        }

        [Fact]
        public async Task ExpressTransactionAsync_ShouldSucceed_EvenIfEmailServiceThrowsException()
        {
            // Arrange
            var dto = new ExpressTransactionDto
            {
                SourceAccountNumber = "10001",
                DestinationAccountNumber = "20002",
                Amount = 250m
            };

            var srcAcc = new SavingsAccount { Id = 1, AccountNumber = "10001", Balance = 1000m, BlockedAmount = 0m, Status = AccountStatus.Activa, UserId = 10 };
            var destAcc = new SavingsAccount { Id = 2, AccountNumber = "20002", Balance = 100m, BlockedAmount = 0m, Status = AccountStatus.Activa, UserId = 20 };
            var srcUser = new User { Id = 10, IsActive = true, Email = "src@artemis.com" };
            var destUser = new User { Id = 20, IsActive = true, Email = "dest@artemis.com" };

            _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync("10001")).ReturnsAsync(srcAcc);
            _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync("20002")).ReturnsAsync(destAcc);
            _mockUserRepo.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(srcUser);
            _mockUserRepo.Setup(r => r.GetByIdAsync(20)).ReturnsAsync(destUser);

            // Simular fallo SMTP
            _mockEmailService.Setup(e => e.SendNotificationEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .ThrowsAsync(new Exception("SMTP Down"));

            // Act
            var act = async () => await _service.ExpressTransactionAsync(dto, 10);

            // Assert
            await act.Should().NotThrowAsync();
            srcAcc.Balance.Should().Be(750m);
            destAcc.Balance.Should().Be(350m);

            _mockUnitOfWork.Verify(u => u.CommitAsync(), Times.Once);
            _mockUnitOfWork.Verify(u => u.RollbackAsync(), Times.Never);
        }

        [Fact]
        public async Task ExpressTransactionAsync_ShouldFail_WhenSourceAccountIsBlocked()
        {
            // Arrange
            var dto = new ExpressTransactionDto
            {
                SourceAccountNumber = "10001",
                DestinationAccountNumber = "20002",
                Amount = 250m
            };

            var srcAcc = new SavingsAccount { Id = 1, AccountNumber = "10001", Balance = 1000m, BlockedAmount = 0m, Status = AccountStatus.Activa, IsBlocked = true, UserId = 10 };

            _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync("10001")).ReturnsAsync(srcAcc);

            // Act
            var act = async () => await _service.ExpressTransactionAsync(dto, 10);

            // Assert
            await act.Should().ThrowAsync<Exception>().WithMessage("La cuenta de origen se encuentra bloqueada.");

            _mockUnitOfWork.Verify(u => u.CommitAsync(), Times.Never);
            _mockUnitOfWork.Verify(u => u.RollbackAsync(), Times.Once);
        }

        [Fact]
        public async Task ExpressTransactionAsync_ShouldFail_WhenSourceAccountBelongsToAnotherClient()
        {
            // Arrange: la cuenta origen pertenece al cliente 99, pero quien transfiere es el cliente 10
            var dto = new ExpressTransactionDto
            {
                SourceAccountNumber = "99901",
                DestinationAccountNumber = "20002",
                Amount = 500m
            };

            var foreignAcc = new SavingsAccount { Id = 5, AccountNumber = "99901", Balance = 10000m, BlockedAmount = 0m, Status = AccountStatus.Activa, UserId = 99 };
            _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync("99901")).ReturnsAsync(foreignAcc);

            // Act
            var act = async () => await _service.ExpressTransactionAsync(dto, 10);

            // Assert
            await act.Should().ThrowAsync<Exception>().WithMessage("*no le pertenece*");
            foreignAcc.Balance.Should().Be(10000m);
            _mockAccountRepo.Verify(r => r.UpdateAsync(It.IsAny<SavingsAccount>()), Times.Never);
            _mockUnitOfWork.Verify(u => u.CommitAsync(), Times.Never);
        }

        private void SetupExpress(decimal balance, SavingsAccount destination)
        {
            _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync("10001")).ReturnsAsync(new SavingsAccount { AccountNumber = "10001", Balance = balance, Status = AccountStatus.Activa, UserId = 10 });
            _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync("20002")).ReturnsAsync(destination);
            _mockUserRepo.Setup(r => r.GetByIdAsync(It.IsAny<int>())).ReturnsAsync((int id) => new User { Id = id, IsActive = true, Email = $"{id}@test.com", FirstName = "Ana", LastName = "Díaz" });
        }

        [Theory]
        [InlineData(10, true, 1)]   // cuenta propia: se registra el rechazo
        [InlineData(10, false, 0)]
        [InlineData(99, true, 0)]   // cuenta ajena: no se escribe en su historial
        public async Task PreviewOwnAccountAsync_Rejected_IsRecordedOnlyInTheClientsAccount(int ownerId, bool register, int expected)
        {
            _mockAccountRepo.Setup(r => r.CountActiveAccountsByClientIdAsync(10)).ReturnsAsync(2);
            _mockUserRepo.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new User { Id = 10, IsActive = true });
            foreach (var number in new[] { "10001", "10002" })
                _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync(number)).ReturnsAsync(new SavingsAccount { AccountNumber = number, Balance = 5m, Status = AccountStatus.Activa, UserId = ownerId });

            var act = () => _service.PreviewOwnAccountAsync(new OwnAccountTransferDto { SourceAccountNumber = "10001", DestinationAccountNumber = "10002", Amount = 50m }, 10, register);

            await act.Should().ThrowAsync<Exception>().WithMessage(ownerId == 10
                ? "No dispone del monto requerido en la cuenta seleccionada."
                : "Las cuentas seleccionadas no son válidas o no le pertenecen.");
            _mockTransactionRepo.Verify(r => r.AddAsync(It.Is<Transaction>(t => t.Status == TransactionStatus.Rechazada)), Times.Exactly(expected));
        }

        private static ExpressTransactionDto Express(decimal amount) => new() { SourceAccountNumber = "10001", DestinationAccountNumber = "20002", Amount = amount };

        [Fact]
        public async Task ExpressTransactionAsync_InsufficientFunds_IsRecordedAsRejectedAfterRollback()
        {
            SetupExpress(100m, new SavingsAccount { AccountNumber = "20002", Status = AccountStatus.Activa, UserId = 20 });
            var rolledBack = false;
            _mockUnitOfWork.Setup(u => u.RollbackAsync()).Callback(() => rolledBack = true).Returns(Task.CompletedTask);
            _mockTransactionRepo.Setup(r => r.AddAsync(It.IsAny<Transaction>()))
                .Callback(() => rolledBack.Should().BeTrue("si no, el rechazo se perdería con la reversión"))
                .ReturnsAsync((Transaction t) => t);

            var act = () => _service.ExpressTransactionAsync(Express(500m), 10);

            await act.Should().ThrowAsync<Exception>().WithMessage("El monto ingresado excede el saldo disponible de la cuenta seleccionada.");
            _mockTransactionRepo.Verify(r => r.AddAsync(It.Is<Transaction>(t => t.Status == TransactionStatus.Rechazada && t.AccountNumber == "10001" && t.RelatedEntity == "20002")), Times.Once);
            _mockTransactionRepo.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task PreviewExpressAsync_UnknownDestination_GivesSpecMessage()
        {
            SetupExpress(1000m, null);

            var act = () => _service.PreviewExpressAsync(Express(500m), 10, registerRejection: true);

            await act.Should().ThrowAsync<Exception>().WithMessage("El número de cuenta ingresado no corresponde a una cuenta válida.");
            _mockTransactionRepo.Verify(r => r.AddAsync(It.IsAny<Transaction>()), Times.Never);
        }

        [Fact]
        public async Task PreviewExpressAsync_Valid_ReturnsHolder()
        {
            SetupExpress(1000m, new SavingsAccount { AccountNumber = "20002", Status = AccountStatus.Activa, UserId = 20 });

            var preview = await _service.PreviewExpressAsync(Express(500m), 10, registerRejection: true);

            preview.DestinationHolderFullName.Should().Be("Ana Díaz");
        }
    }
}
