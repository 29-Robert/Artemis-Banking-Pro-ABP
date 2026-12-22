using ArtemisBankingPro.Application.DTOs.Beneficiaries;
using ArtemisBankingPro.Application.DTOs.Cashier;
using ArtemisBankingPro.Application.DTOs.Transactions;
using ArtemisBankingPro.Application.Features.Accounts.Commands;
using ArtemisBankingPro.Application.Interfaces.Services;
using Moq;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using AccountResponse = ArtemisBankingPro.Application.DTOs.Account.AccountResponseDto;

namespace ArtemisBankingPro.Tests.Features.Accounts.Handlers
{
    public class TransferAndCashierCommandHandlersTests
    {
        private readonly Mock<ITransactionService> _transactions = new();
        private readonly Mock<ICashierService> _cashier = new();
        private readonly Mock<IBeneficiaryService> _beneficiaries = new();

        private TransferCommandHandler Transfer() => new(_transactions.Object, _cashier.Object, _beneficiaries.Object);

        [Fact]
        public async Task OwnAccount_Success_ReturnsApprovedWithAmount()
        {
            _transactions.Setup(s => s.OwnAccountTransferAsync(It.IsAny<OwnAccountTransferDto>(), "10"))
                .ReturnsAsync(new AccountResponse { IsSuccess = true, Message = "ok" });

            var result = await Transfer().Handle(new TransferCommand
            {
                IsOwnAccount = true, ClientId = "10", SourceAccountNumber = "111111111", DestinationAccountNumber = "222222222", Amount = 500
            }, CancellationToken.None);

            Assert.True(result.Approved);
            Assert.Equal(500, result.AppliedAmount);
            _transactions.Verify(s => s.OwnAccountTransferAsync(It.Is<OwnAccountTransferDto>(d =>
                d.SourceAccountNumber == "111111111" && d.DestinationAccountNumber == "222222222" && d.Amount == 500), "10"), Times.Once);
        }

        [Fact]
        public async Task OwnAccount_Rejected_ReturnsReasonAndZeroAmount()
        {
            _transactions.Setup(s => s.OwnAccountTransferAsync(It.IsAny<OwnAccountTransferDto>(), "10"))
                .ReturnsAsync(new AccountResponse { IsSuccess = false, Message = "Fondos insuficientes" });

            var result = await Transfer().Handle(new TransferCommand { IsOwnAccount = true, ClientId = "10", Amount = 500 }, CancellationToken.None);

            Assert.False(result.Approved);
            Assert.Equal(0, result.AppliedAmount);
            Assert.Equal("Fondos insuficientes", result.RejectionReason);
        }

        [Fact]
        public async Task OwnAccount_WithoutClient_Throws()
        {
            await Assert.ThrowsAsync<ArgumentException>(() =>
                Transfer().Handle(new TransferCommand { IsOwnAccount = true }, CancellationToken.None));
        }

        [Fact]
        public async Task ThirdParty_WithCashier_GoesToCashierService()
        {
            var expected = new TransactionResponseDto { Approved = true, AppliedAmount = 300 };
            _cashier.Setup(s => s.ProcessThirdPartyTransferAsync(It.IsAny<ThirdPartyTransferRequestDto>(), 7)).ReturnsAsync(expected);

            var result = await Transfer().Handle(new TransferCommand { IsThirdParty = true, CashierId = 7, Amount = 300 }, CancellationToken.None);

            Assert.Same(expected, result);
            _transactions.VerifyNoOtherCalls();
            _beneficiaries.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task Beneficiary_GoesToBeneficiaryService_WithClientId()
        {
            var result = await Transfer().Handle(new TransferCommand { IsBeneficiary = true, ClientId = "10", Amount = 50 }, CancellationToken.None);

            Assert.True(result.Approved);
            _beneficiaries.Verify(s => s.TransferToBeneficiaryAsync(It.Is<ExpressTransactionDto>(d => d.Amount == 50), 10), Times.Once);
            _transactions.Verify(s => s.ExpressTransactionAsync(It.IsAny<ExpressTransactionDto>(), It.IsAny<int>()), Times.Never);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Preview_GoesToTheRightService(bool isBeneficiary)
        {
            await new PreviewTransferCommandHandler(_transactions.Object, _beneficiaries.Object).Handle(
                new PreviewTransferCommand { IsBeneficiary = isBeneficiary, ClientId = 10, Amount = 50, RegisterRejection = true }, CancellationToken.None);

            _beneficiaries.Verify(s => s.PreviewTransferAsync(It.Is<ExpressTransactionDto>(d => d.Amount == 50), 10, true), isBeneficiary ? Times.Once : Times.Never);
            _transactions.Verify(s => s.PreviewExpressAsync(It.Is<ExpressTransactionDto>(d => d.Amount == 50), 10, true), isBeneficiary ? Times.Never : Times.Once);
        }

        [Fact]
        public async Task Preview_OwnAccount_GoesToOwnAccountValidation()
        {
            await new PreviewTransferCommandHandler(_transactions.Object, _beneficiaries.Object).Handle(
                new PreviewTransferCommand { IsOwnAccount = true, ClientId = 10, Amount = 50 }, CancellationToken.None);

            _transactions.Verify(s => s.PreviewOwnAccountAsync(It.Is<OwnAccountTransferDto>(d => d.Amount == 50), 10, false), Times.Once);
            _transactions.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task Express_EmailWarning_IsReturnedToTheScreen()
        {
            _transactions.Setup(s => s.ExpressTransactionAsync(It.IsAny<ExpressTransactionDto>(), 10)).ReturnsAsync("aviso");

            var result = await Transfer().Handle(new TransferCommand { ClientId = "10", Amount = 50 }, CancellationToken.None);

            Assert.True(result.Approved);
            Assert.Equal("aviso", result.WarningMessage);
        }

        [Fact]
        public async Task Express_GoesToTransactionService_WithClientId()
        {
            await Transfer().Handle(new TransferCommand { ClientId = "10", Amount = 50 }, CancellationToken.None);

            _transactions.Verify(s => s.ExpressTransactionAsync(It.Is<ExpressTransactionDto>(d => d.Amount == 50), 10), Times.Once);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("abc")]
        public async Task Express_WithoutValidClient_Throws_AndMovesNoMoney(string? clientId)
        {
            await Assert.ThrowsAsync<ArgumentException>(() =>
                Transfer().Handle(new TransferCommand { ClientId = clientId, Amount = 50 }, CancellationToken.None));
            _transactions.VerifyNoOtherCalls();
            _beneficiaries.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task Deposit_DelegatesToCashier()
        {
            await new DepositCommandHandler(_cashier.Object).Handle(
                new DepositCommand { DestinationAccountNumber = "111111111", Amount = 100, CashierId = 2 }, CancellationToken.None);

            _cashier.Verify(s => s.ProcessDepositAsync(It.Is<DepositRequestDto>(d => d.DestinationAccountNumber == "111111111" && d.Amount == 100), 2), Times.Once);
        }

        [Fact]
        public async Task Withdraw_DelegatesToCashier()
        {
            await new WithdrawCommandHandler(_cashier.Object).Handle(
                new WithdrawCommand { SourceAccountNumber = "111111111", Amount = 100, CashierId = 2 }, CancellationToken.None);

            _cashier.Verify(s => s.ProcessWithdrawalAsync(It.Is<WithdrawRequestDto>(d => d.SourceAccountNumber == "111111111" && d.Amount == 100), 2), Times.Once);
        }

        [Fact]
        public async Task PayCreditCard_DelegatesToCashier()
        {
            await new PayCreditCardCommandHandler(_cashier.Object).Handle(
                new PayCreditCardCommand { SourceAccountNumber = "111111111", CardNumber = "4111111111111111", Amount = 100, CashierId = 2 }, CancellationToken.None);

            _cashier.Verify(s => s.ProcessCreditCardPaymentAsync(It.Is<PayCreditCardRequestDto>(d => d.CardNumber == "4111111111111111" && d.Amount == 100), 2), Times.Once);
        }

        [Fact]
        public async Task PayLoan_DelegatesToCashier()
        {
            await new PayLoanCommandHandler(_cashier.Object).Handle(
                new PayLoanCommand { SourceAccountNumber = "111111111", LoanNumber = "123456789", Amount = 100, CashierId = 2 }, CancellationToken.None);

            _cashier.Verify(s => s.ProcessLoanPaymentAsync(It.Is<PayLoanRequestDto>(d => d.LoanNumber == "123456789" && d.Amount == 100), 2), Times.Once);
        }

        [Fact]
        public async Task CreateBeneficiary_DelegatesWithClientId()
        {
            await new CreateBeneficiaryCommandHandler(_beneficiaries.Object).Handle(
                new CreateBeneficiaryCommand { ClientId = 10, AccountNumber = "222222222" }, CancellationToken.None);

            _beneficiaries.Verify(s => s.AddBeneficiaryAsync(10, It.Is<CreateBeneficiaryDto>(d => d.AccountNumber == "222222222")), Times.Once);
        }
    }
}
