using ArtemisBankingPro.Application.DTOs.Beneficiaries;
using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Application.Interfaces.Repositories;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Application.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using FluentAssertions;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace ArtemisBankingPro.Tests.Services
{
    public class BeneficiaryServiceTests
    {
        private readonly Mock<IBeneficiaryRepository> _mockBeneficiaryRepo;
        private readonly Mock<ISavingsAccountRepository> _mockAccountRepo;
        private readonly Mock<ITransactionRepository> _mockTransactionRepo;
        private readonly Mock<IEmailService> _mockEmailService;
        private readonly Mock<IUnitOfWork> _mockUnitOfWork;
        private readonly Mock<IUserRepository> _mockUserRepo;
        private readonly BeneficiaryService _service;

        public BeneficiaryServiceTests()
        {
            _mockBeneficiaryRepo = new Mock<IBeneficiaryRepository>();
            _mockAccountRepo = new Mock<ISavingsAccountRepository>();
            _mockTransactionRepo = new Mock<ITransactionRepository>();
            _mockEmailService = new Mock<IEmailService>();
            _mockUnitOfWork = new Mock<IUnitOfWork>();
            _mockUserRepo = new Mock<IUserRepository>();

            _service = new BeneficiaryService(
                _mockBeneficiaryRepo.Object,
                _mockAccountRepo.Object,
                _mockTransactionRepo.Object,
                _mockEmailService.Object,
                _mockUnitOfWork.Object,
                _mockUserRepo.Object
            );
        }

        [Fact]
        public async Task AddBeneficiaryAsync_ShouldSucceed_WhenDataIsValid()
        {
            // Arrange
            int clientId = 1;
            var dto = new CreateBeneficiaryDto
            {
                AccountNumber = "987654321",
                Alias = "My Friend"
            };

            var targetAccount = new SavingsAccount
            {
                Id = 2,
                AccountNumber = "987654321",
                Status = AccountStatus.Activa,
                UserId = 2,
                User = new User { FirstName = "Friend", LastName = "User" }
            };

            _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync("987654321")).ReturnsAsync(targetAccount);
            _mockBeneficiaryRepo.Setup(r => r.GetByClientAsync(clientId)).ReturnsAsync(new List<Beneficiary>());
            _mockBeneficiaryRepo.Setup(r => r.AddAsync(It.IsAny<Beneficiary>()))
                .ReturnsAsync((Beneficiary b) => b);

            // Act
            var result = await _service.AddBeneficiaryAsync(clientId, dto);

            // Assert
            result.Should().NotBeNull();
            result.AccountNumber.Should().Be("987654321");
            result.Alias.Should().Be("My Friend");

            _mockBeneficiaryRepo.Verify(r => r.AddAsync(It.IsAny<Beneficiary>()), Times.Once);
            _mockBeneficiaryRepo.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task AddBeneficiaryAsync_ShouldThrowException_WhenAddingSelf()
        {
            // Arrange
            int clientId = 1;
            var dto = new CreateBeneficiaryDto
            {
                AccountNumber = "111111111",
                Alias = "My Self"
            };

            var targetAccount = new SavingsAccount
            {
                Id = 1,
                AccountNumber = "111111111",
                Status = AccountStatus.Activa,
                UserId = 1 // Same UserId as clientId
            };

            _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync("111111111")).ReturnsAsync(targetAccount);

            // Act
            Func<Task> act = async () => await _service.AddBeneficiaryAsync(clientId, dto);

            // Assert
            await act.Should().ThrowAsync<Exception>()
                .WithMessage("No puede agregar una cuenta propia como beneficiario. Utilice la opción Transferencia para mover fondos entre sus cuentas.");

            _mockBeneficiaryRepo.Verify(r => r.AddAsync(It.IsAny<Beneficiary>()), Times.Never);
        }

        [Fact]
        public async Task AddBeneficiaryAsync_ShouldThrowException_WhenTargetAccountIsCancelled()
        {
            // Arrange
            int clientId = 1;
            var dto = new CreateBeneficiaryDto
            {
                AccountNumber = "987654321",
                Alias = "My Friend"
            };

            var targetAccount = new SavingsAccount
            {
                Id = 2,
                AccountNumber = "987654321",
                Status = AccountStatus.Cancelada, // Cancelada
                UserId = 2
            };

            _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync("987654321")).ReturnsAsync(targetAccount);

            // Act
            Func<Task> act = async () => await _service.AddBeneficiaryAsync(clientId, dto);

            // Assert
            await act.Should().ThrowAsync<Exception>()
                .WithMessage("No puede agregar una cuenta cancelada como beneficiario.");
        }

        [Fact]
        public async Task AddBeneficiaryAsync_ShouldThrowException_WhenAlreadyExists()
        {
            // Arrange
            int clientId = 1;
            var dto = new CreateBeneficiaryDto
            {
                AccountNumber = "987654321",
                Alias = "My Friend"
            };

            var targetAccount = new SavingsAccount
            {
                Id = 2,
                AccountNumber = "987654321",
                Status = AccountStatus.Activa,
                UserId = 2
            };

            var existingBeneficiaries = new List<Beneficiary>
            {
                new Beneficiary { BeneficiaryAccountNumber = "987654321", ClientId = clientId }
            };

            _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync("987654321")).ReturnsAsync(targetAccount);
            _mockBeneficiaryRepo.Setup(r => r.GetByClientAsync(clientId)).ReturnsAsync(existingBeneficiaries);

            // Act
            Func<Task> act = async () => await _service.AddBeneficiaryAsync(clientId, dto);

            // Assert
            await act.Should().ThrowAsync<Exception>()
                .WithMessage("Esta cuenta ya se encuentra registrada como beneficiario.");
        }

        [Fact]
        public async Task RemoveBeneficiaryAsync_ShouldThrow_WhenBeneficiaryBelongsToAnotherClient()
        {
            // Arrange: el beneficiario 7 es del cliente 2; el cliente 1 intenta eliminarlo
            var beneficiary = new Beneficiary { Id = 7, ClientId = 2, BeneficiaryAccountNumber = "555555555" };
            _mockBeneficiaryRepo.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(beneficiary);

            // Act
            Func<Task> act = async () => await _service.RemoveBeneficiaryAsync(7, 1);

            // Assert
            await act.Should().ThrowAsync<Exception>().WithMessage("El beneficiario no existe.");
            _mockBeneficiaryRepo.Verify(r => r.DeleteAsync(It.IsAny<Beneficiary>()), Times.Never);
        }

        [Fact]
        public async Task TransferToBeneficiaryAsync_ShouldThrow_WhenDestinationIsNotABeneficiary()
        {
            // Arrange: el cliente 1 no tiene registrada la cuenta destino como beneficiario
            _mockBeneficiaryRepo.Setup(r => r.GetByClientAsync(1)).ReturnsAsync(new List<Beneficiary>());
            var dto = new ArtemisBankingPro.Application.DTOs.Transactions.ExpressTransactionDto
            {
                SourceAccountNumber = "111111111",
                DestinationAccountNumber = "222222222",
                Amount = 100m
            };

            // Act
            Func<Task> act = async () => await _service.TransferToBeneficiaryAsync(dto, 1);

            // Assert
            await act.Should().ThrowAsync<Exception>().WithMessage("*no está registrada como uno de sus beneficiarios*");
            _mockUnitOfWork.Verify(u => u.BeginTransactionAsync(), Times.Never);
        }

        [Fact]
        public async Task TransferToBeneficiaryAsync_ShouldThrow_WhenSourceAccountBelongsToAnotherClient()
        {
            // Arrange: la cuenta destino sí es beneficiaria, pero la cuenta origen es del cliente 99
            _mockBeneficiaryRepo.Setup(r => r.GetByClientAsync(1))
                .ReturnsAsync(new List<Beneficiary> { new Beneficiary { ClientId = 1, BeneficiaryAccountNumber = "222222222" } });
            var foreignAcc = new SavingsAccount { AccountNumber = "999999999", Balance = 5000m, Status = AccountStatus.Activa, UserId = 99 };
            _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync("999999999")).ReturnsAsync(foreignAcc);
            var dto = new ArtemisBankingPro.Application.DTOs.Transactions.ExpressTransactionDto
            {
                SourceAccountNumber = "999999999",
                DestinationAccountNumber = "222222222",
                Amount = 100m
            };

            // Act
            Func<Task> act = async () => await _service.TransferToBeneficiaryAsync(dto, 1);

            // Assert
            await act.Should().ThrowAsync<Exception>().WithMessage("*no le pertenece*");
            foreignAcc.Balance.Should().Be(5000m);
            _mockUnitOfWork.Verify(u => u.CommitAsync(), Times.Never);
            _mockUnitOfWork.Verify(u => u.RollbackAsync(), Times.Once);
        }
        private (SavingsAccount src, SavingsAccount tgt) SetupValidBeneficiaryTransfer(decimal sourceBalance = 1000m)
        {
            _mockBeneficiaryRepo.Setup(r => r.GetByClientAsync(1))
                .ReturnsAsync(new List<Beneficiary> { new Beneficiary { ClientId = 1, BeneficiaryAccountNumber = "222222222" } });
            var src = new SavingsAccount { AccountNumber = "111111111", Balance = sourceBalance, Status = AccountStatus.Activa, UserId = 1 };
            var tgt = new SavingsAccount { AccountNumber = "222222222", Balance = 50m, Status = AccountStatus.Activa, UserId = 2 };
            _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync("111111111")).ReturnsAsync(src);
            _mockAccountRepo.Setup(r => r.GetByAccountNumberAsync("222222222")).ReturnsAsync(tgt);
            _mockUserRepo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new User { Id = 1, IsActive = true, Email = "a@test.com" });
            _mockUserRepo.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(new User { Id = 2, IsActive = true, Email = "b@test.com", FirstName = "Berta", LastName = "Peña" });
            return (src, tgt);
        }

        private static ArtemisBankingPro.Application.DTOs.Transactions.ExpressTransactionDto Dto(decimal amount) => new()
        {
            SourceAccountNumber = "111111111",
            DestinationAccountNumber = "222222222",
            Amount = amount
        };

        [Fact]
        public async Task TransferToBeneficiaryAsync_Valid_MovesMoney_RecordsBothTransactions_AndCommits()
        {
            var (src, tgt) = SetupValidBeneficiaryTransfer();

            await _service.TransferToBeneficiaryAsync(Dto(300m), 1);

            src.Balance.Should().Be(700m);
            tgt.Balance.Should().Be(350m);
            _mockTransactionRepo.Verify(r => r.AddAsync(It.Is<Transaction>(t => t.AccountNumber == "111111111" && t.Type == TransactionType.Debito && t.Amount == 300m)), Times.Once);
            _mockTransactionRepo.Verify(r => r.AddAsync(It.Is<Transaction>(t => t.AccountNumber == "222222222" && t.Type == TransactionType.Credito && t.Amount == 300m)), Times.Once);
            _mockUnitOfWork.Verify(u => u.CommitAsync(), Times.Once);
            _mockUnitOfWork.Verify(u => u.RollbackAsync(), Times.Never);
        }

        [Fact]
        public async Task TransferToBeneficiaryAsync_InsufficientFunds_RollsBack_AndMovesNothing()
        {
            var (src, tgt) = SetupValidBeneficiaryTransfer(sourceBalance: 100m);

            Func<Task> act = () => _service.TransferToBeneficiaryAsync(Dto(300m), 1);

            await act.Should().ThrowAsync<Exception>().WithMessage("No dispone de fondos suficientes para realizar esta transacción.");
            src.Balance.Should().Be(100m);
            tgt.Balance.Should().Be(50m);
            _mockUnitOfWork.Verify(u => u.RollbackAsync(), Times.Once);
            _mockUnitOfWork.Verify(u => u.CommitAsync(), Times.Never);
            VerifyRejectedOnce();
        }

        [Fact]
        public async Task TransferToBeneficiaryAsync_EmailFailure_DoesNotUndoTransfer()
        {
            var (src, _) = SetupValidBeneficiaryTransfer();
            _mockEmailService.Setup(e => e.SendNotificationEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .ThrowsAsync(new Exception("SMTP caído"));

            var warning = await _service.TransferToBeneficiaryAsync(Dto(300m), 1);

            warning.Should().Be("La transacción fue realizada correctamente, pero no fue posible enviar una o más notificaciones por correo.");
            src.Balance.Should().Be(700m);
            _mockUnitOfWork.Verify(u => u.RollbackAsync(), Times.Never);
        }

        private void VerifyRejectedOnce() =>
            _mockTransactionRepo.Verify(r => r.AddAsync(It.Is<Transaction>(t =>
                t.AccountNumber == "111111111" && t.Status == TransactionStatus.Rechazada &&
                t.Amount == 300m && t.RelatedEntity == "222222222")), Times.Once);

        [Fact]
        public async Task TransferToBeneficiaryAsync_NotifiesSenderAndRecipient_AndRecordsBothSides()
        {
            SetupValidBeneficiaryTransfer();

            var warning = await _service.TransferToBeneficiaryAsync(Dto(300m), 1);

            warning.Should().BeNull();
            _mockEmailService.Verify(e => e.SendNotificationEmailAsync("a@test.com", "Transacción realizada a la cuenta 2222", It.Is<string>(b => b.Contains("300.00") && !b.Contains("222222222"))), Times.Once);
            _mockEmailService.Verify(e => e.SendNotificationEmailAsync("b@test.com", "Transacción enviada desde la cuenta 1111", It.Is<string>(b => b.Contains("300.00") && !b.Contains("111111111"))), Times.Once);
            _mockTransactionRepo.Verify(r => r.AddAsync(It.Is<Transaction>(t => t.AccountNumber == "111111111" && t.RelatedEntity == "222222222")), Times.Once);
            _mockTransactionRepo.Verify(r => r.AddAsync(It.Is<Transaction>(t => t.AccountNumber == "222222222" && t.RelatedEntity == "111111111")), Times.Once);
        }

        [Fact]
        public async Task PreviewTransferAsync_Valid_ReturnsHolder_AndMovesNothing()
        {
            var (src, _) = SetupValidBeneficiaryTransfer();

            var preview = await _service.PreviewTransferAsync(Dto(300m), 1, registerRejection: true);

            preview.DestinationHolderFullName.Should().Be("Berta Peña");
            src.Balance.Should().Be(1000m);
            _mockTransactionRepo.Verify(r => r.AddAsync(It.IsAny<Transaction>()), Times.Never);
        }

        [Theory]
        [InlineData(true, 1)]
        [InlineData(false, 0)]
        public async Task PreviewTransferAsync_InsufficientFunds_RegistersRejectionOnlyWhenAsked(bool register, int expected)
        {
            SetupValidBeneficiaryTransfer(sourceBalance: 100m);

            Func<Task> act = () => _service.PreviewTransferAsync(Dto(300m), 1, register);

            await act.Should().ThrowAsync<BusinessException>().WithMessage("No dispone de fondos suficientes para realizar esta transacción.");
            _mockTransactionRepo.Verify(r => r.AddAsync(It.Is<Transaction>(t => t.Status == TransactionStatus.Rechazada)), Times.Exactly(expected));
        }

        [Fact]
        public async Task PreviewTransferAsync_CancelledBeneficiaryAccount_IsNotAvailable()
        {
            var (_, tgt) = SetupValidBeneficiaryTransfer();
            tgt.Status = AccountStatus.Cancelada;

            Func<Task> act = () => _service.PreviewTransferAsync(Dto(300m), 1, registerRejection: true);

            await act.Should().ThrowAsync<BusinessException>().WithMessage("La cuenta del beneficiario no se encuentra disponible.");
        }

        [Fact]
        public async Task RemoveBeneficiaryAsync_OwnBeneficiary_IsDeleted()
        {
            var beneficiary = new Beneficiary { Id = 5, ClientId = 1, BeneficiaryAccountNumber = "222222222" };
            _mockBeneficiaryRepo.Setup(r => r.GetByIdAsync(5)).ReturnsAsync(beneficiary);

            await _service.RemoveBeneficiaryAsync(5, 1);

            _mockBeneficiaryRepo.Verify(r => r.DeleteAsync(beneficiary), Times.Once);
            _mockBeneficiaryRepo.Verify(r => r.SaveChangesAsync(), Times.Once);
        }
    }
}
