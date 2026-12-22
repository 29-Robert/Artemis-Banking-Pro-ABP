using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Application.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Persistence.Contexts;
using ArtemisBankingPro.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Moq;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace ArtemisBankingPro.Tests.Services
{
    /// <summary>
    /// Pagos del cliente desde su propia cuenta (enunciado: "Pago a tarjeta de crédito" y "Pago a préstamo").
    /// </summary>
    public class OwnAccountPaymentsTests
    {
        private const int ClientId = 11;
        private const int OtherClientId = 12;
        private const string Account = "110000001";
        private const string LoanNumber = "500000001";
        private const string CardNumber = "4444333322221111";

        private readonly ApplicationDbContext _db;
        private readonly SavingsAccountService _service;

        public OwnAccountPaymentsTests()
        {
            _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

            _db.Roles.Add(new Role { Id = (int)Roles.Cliente, Name = "Cliente" });
            _db.Users.Add(new User { Id = ClientId, Username = "rosa", Email = "rosa@test.com", RoleId = (int)Roles.Cliente, IsActive = true });
            _db.Users.Add(new User { Id = OtherClientId, Username = "otro", Email = "otro@test.com", RoleId = (int)Roles.Cliente, IsActive = true });
            _db.SavingsAccounts.Add(new SavingsAccount { UserId = ClientId, AccountNumber = Account, Balance = 5000m, Status = AccountStatus.Activa, IsPrincipal = true });
            _db.SaveChanges();

            _service = new SavingsAccountService(
                new SavingsAccountRepository(_db), new TransactionRepository(_db), new UserRepository(_db),
                new LoanRepository(_db), new CreditCardRepository(_db), new Mock<IEmailService>().Object);
        }

        private Loan AddLoan(int clientId = ClientId, string status = "Activo", params (decimal pending, string state, bool late)[] installments)
        {
            var loan = new Loan { ClientId = clientId, LoanNumber = LoanNumber, CapitalAmount = 10000m, Status = status, TermInMonths = installments.Length };
            for (var i = 0; i < installments.Length; i++)
            {
                loan.Installments.Add(new LoanInstallment
                {
                    InstallmentNumber = i + 1,
                    DueDate = DateTime.UtcNow.AddMonths(i - 1),
                    InstallmentAmount = 1000m,
                    PendingInstallmentAmount = installments[i].pending,
                    PaymentStatus = installments[i].state,
                    IsLate = installments[i].late
                });
            }
            _db.Loans.Add(loan);
            _db.SaveChanges();
            return loan;
        }

        private CreditCard AddCard(int clientId = ClientId, decimal debt = 800m, string status = "Activa")
        {
            var card = new CreditCard { ClientId = clientId, CardNumber = CardNumber, CreditLimit = 5000m, CurrentDebt = debt, Status = status, CvcHash = "h", ExpirationMonth = "12", ExpirationYear = "2099" };
            _db.CreditCards.Add(card);
            _db.SaveChanges();
            return card;
        }

        private decimal Balance() => _db.SavingsAccounts.Single(a => a.AccountNumber == Account).Balance;

        // ---------------- Préstamos

        [Fact]
        public async Task Loan_PaysOldestInstallmentFirst_LeavesNextPartial_AndClearsLateFlag()
        {
            var loan = AddLoan(installments: new[] { (1000m, "Pendiente", true), (1000m, "Pendiente", false), (1000m, "Pendiente", false) });

            await _service.ProcessLoanPaymentOwnAccountAsync(Account, LoanNumber, 1500m, ClientId.ToString());

            var cuotas = loan.Installments.OrderBy(i => i.InstallmentNumber).ToList();
            Assert.Equal(("Pagada", 0m, false), (cuotas[0].PaymentStatus, cuotas[0].PendingInstallmentAmount, cuotas[0].IsLate));
            Assert.Equal(("Parcial", 500m), (cuotas[1].PaymentStatus, cuotas[1].PendingInstallmentAmount));
            Assert.Equal(("Pendiente", 1000m), (cuotas[2].PaymentStatus, cuotas[2].PendingInstallmentAmount));
            Assert.Equal("Activo", loan.Status);
            Assert.Equal(3500m, Balance());
            var tx = _db.Transactions.Single();
            Assert.Equal((1500m, TransactionType.Debito, TransactionStatus.Aprobada), (tx.Amount, tx.Type, tx.Status));
        }

        [Fact]
        public async Task Loan_PartiallyPaidInstallment_IsPaidBeforeLaterOnes()
        {
            var loan = AddLoan(installments: new[] { (0m, "Pagada", false), (300m, "Parcial", false), (1000m, "Pendiente", false) });

            await _service.ProcessLoanPaymentOwnAccountAsync(Account, LoanNumber, 300m, ClientId.ToString());

            var cuotas = loan.Installments.OrderBy(i => i.InstallmentNumber).ToList();
            Assert.Equal("Pagada", cuotas[1].PaymentStatus);
            Assert.Equal(1000m, cuotas[2].PendingInstallmentAmount);
        }

        [Fact]
        public async Task Loan_Overpayment_ChargesOnlyPendingDebt_AndCompletesLoan()
        {
            var loan = AddLoan(installments: new[] { (1000m, "Pendiente", false), (1000m, "Pendiente", false) });

            await _service.ProcessLoanPaymentOwnAccountAsync(Account, LoanNumber, 3000m, ClientId.ToString());

            Assert.Equal(3000m, Balance());               // 5000 - 2000, no 5000 - 3000
            Assert.Equal(2000m, _db.Transactions.Single().Amount);
            Assert.All(loan.Installments, i => Assert.Equal("Pagada", i.PaymentStatus));
            Assert.Equal("Completado", loan.Status);       // mismo estado que usa el cajero
        }

        [Fact]
        public async Task Loan_OfAnotherClient_IsRejected_WithoutMovingMoney()
        {
            AddLoan(clientId: OtherClientId, installments: new[] { (1000m, "Pendiente", false) });

            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                _service.ProcessLoanPaymentOwnAccountAsync(Account, LoanNumber, 500m, ClientId.ToString()));

            Assert.Contains("no le pertenece", ex.Message);
            Assert.Equal(5000m, Balance());
        }

        [Fact]
        public async Task Loan_Completed_IsRejected()
        {
            AddLoan(status: "Completado", installments: new[] { (0m, "Pagada", false) });

            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                _service.ProcessLoanPaymentOwnAccountAsync(Account, LoanNumber, 500m, ClientId.ToString()));

            Assert.Contains("no está activo", ex.Message);
            Assert.Equal(5000m, Balance());
        }

        [Fact]
        public async Task Loan_WithoutPendingInstallments_ShowsSpecMessage()
        {
            AddLoan(installments: new[] { (0m, "Pagada", false) });

            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                _service.ProcessLoanPaymentOwnAccountAsync(Account, LoanNumber, 500m, ClientId.ToString()));

            Assert.Equal("El préstamo seleccionado no tiene cuotas pendientes de pago.", ex.Message);
        }

        [Fact]
        public async Task Loan_InsufficientFunds_RegistersRejectedAttempt_AndChangesNothing()
        {
            var loan = AddLoan(installments: new[] { (6000m, "Pendiente", false) });

            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                _service.ProcessLoanPaymentOwnAccountAsync(Account, LoanNumber, 6000m, ClientId.ToString()));

            Assert.Equal("No dispone del monto requerido en la cuenta seleccionada.", ex.Message);
            Assert.Equal(5000m, Balance());
            Assert.Equal(6000m, loan.Installments.Single().PendingInstallmentAmount);
            Assert.Equal(TransactionStatus.Rechazada, _db.Transactions.Single().Status);
        }

        [Fact]
        public async Task Loan_FundsAreCheckedAgainstEffectiveAmount_NotTypedAmount()
        {
            // Debe 2000 y tiene 5000: aunque escriba 9000 el pago efectivo (2000) sí alcanza.
            AddLoan(installments: new[] { (2000m, "Pendiente", false) });

            await _service.ProcessLoanPaymentOwnAccountAsync(Account, LoanNumber, 9000m, ClientId.ToString());

            Assert.Equal(3000m, Balance());
        }

        // ---------------- Tarjetas

        [Fact]
        public async Task Card_OfAnotherClient_IsRejected_WithoutMovingMoney()
        {
            AddCard(clientId: OtherClientId);

            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                _service.ProcessCreditCardPaymentOwnAccountAsync(Account, CardNumber, 100m, ClientId.ToString()));

            Assert.Contains("no le pertenece", ex.Message);
            Assert.Equal(5000m, Balance());
            Assert.Equal(800m, _db.CreditCards.Single().CurrentDebt);
        }

        [Fact]
        public async Task Card_WithoutDebt_ShowsSpecMessage()
        {
            AddCard(debt: 0m);

            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                _service.ProcessCreditCardPaymentOwnAccountAsync(Account, CardNumber, 100m, ClientId.ToString()));

            Assert.Equal("La tarjeta seleccionada no tiene deuda pendiente.", ex.Message);
        }

        [Fact]
        public async Task Card_InsufficientFunds_RegistersRejectedAttempt()
        {
            AddCard(debt: 4900m);
            _db.SavingsAccounts.Single().BlockedAmount = 1000m; // disponible: 4000
            _db.SaveChanges();

            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                _service.ProcessCreditCardPaymentOwnAccountAsync(Account, CardNumber, 4900m, ClientId.ToString()));

            Assert.Equal("No dispone del monto requerido en la cuenta seleccionada.", ex.Message);
            Assert.Equal(4900m, _db.CreditCards.Single().CurrentDebt);
            var tx = _db.Transactions.Single();
            Assert.Equal(TransactionStatus.Rechazada, tx.Status);
            Assert.DoesNotContain(CardNumber, tx.Description);
            Assert.Equal("1111", tx.RelatedEntity);
        }

        // ---------------- Avances de efectivo

        private Task Advance(decimal amount) => _service.ProcessCashAdvanceAsync(Account, CardNumber, amount, ClientId.ToString());

        [Fact]
        public async Task Advance_Approved_ChargesInterest_AndRecordsBothHistories()
        {
            AddCard(debt: 0m);

            await Advance(100m);

            Assert.Equal(5100m, Balance());
            Assert.Equal(106.25m, _db.CreditCards.Single().CurrentDebt);
            Assert.Equal("1111", _db.Transactions.Single().RelatedEntity);
            var consumption = _db.CreditCardConsumptions.Single();
            Assert.Equal(("AVANCE", 106.25m, "APROBADA"), (consumption.CommerceName, consumption.Amount, consumption.Status));
        }

        [Fact]
        public async Task Advance_OverAvailableCredit_IsRecordedAsRejected_AndMovesNothing()
        {
            AddCard(debt: 4900m);

            var ex = await Assert.ThrowsAsync<BusinessException>(() => Advance(100m)); // 100 + 6.25 > 100 disponibles

            Assert.Equal("El avance solicitado excede el crédito disponible de la tarjeta seleccionada.", ex.Message);
            Assert.Equal(5000m, Balance());
            Assert.Equal(4900m, _db.CreditCards.Single().CurrentDebt);
            Assert.Equal("RECHAZADA", _db.CreditCardConsumptions.Single().Status);
            Assert.Empty(_db.Transactions);
        }

        [Fact]
        public async Task Advance_WithSomeoneElsesCard_IsRefused()
        {
            AddCard(clientId: OtherClientId, debt: 0m);

            var ex = await Assert.ThrowsAsync<BusinessException>(() => Advance(100m));

            Assert.Equal("La tarjeta de crédito no existe o no le pertenece.", ex.Message);
            Assert.Equal(0m, _db.CreditCards.Single().CurrentDebt);
            Assert.Equal(5000m, Balance());
        }

        [Fact]
        public async Task Advance_WithExpiredCard_IsRefused()
        {
            AddCard(debt: 0m).ExpirationYear = "2020";
            _db.SaveChanges();

            var ex = await Assert.ThrowsAsync<BusinessException>(() => Advance(100m));

            Assert.Equal("La tarjeta seleccionada se encuentra vencida.", ex.Message);
        }

        // ---------------- Inicio del cliente

        [Fact]
        public async Task Home_ShowsLoanDebtAndStatus_AndMasksTheCard()
        {
            AddLoan(installments: new[] { (0m, "Pagada", false), (1000m, "Pendiente", true), (400m, "Parcial", false) });
            AddCard();
            _db.SavingsAccounts.Add(new SavingsAccount { UserId = ClientId, AccountNumber = "110000002", Balance = 9000m, Type = AccountType.Secundaria, Status = AccountStatus.Activa });
            _db.SaveChanges();
            _db.ChangeTracker.Clear(); // sin esto EF completaría las cuotas aunque la consulta no las pidiera

            var home = await _service.GetClientHomeDataAsync(ClientId.ToString());

            var loan = Assert.Single(home.Loans);
            Assert.Equal((1400m, 1, "En mora"), (loan.TotalAmountToPay, loan.PaidInstallments, loan.ClientPaymentStatus));
            var card = Assert.Single(home.CreditCards);
            Assert.DoesNotContain(CardNumber, card.MaskedCardNumber);
            Assert.EndsWith("1111", card.MaskedCardNumber);
            Assert.Equal("12/99", card.ExpirationDate);
            Assert.Equal(new[] { Account, "110000002" }, home.Accounts.Select(a => a.AccountNumber)); // la principal primero
        }

        [Fact]
        public async Task Card_Payment_ReducesDebtAndBalance()
        {
            AddCard(debt: 800m);

            await _service.ProcessCreditCardPaymentOwnAccountAsync(Account, CardNumber, 300m, ClientId.ToString());

            Assert.Equal(500m, _db.CreditCards.Single().CurrentDebt);
            Assert.Equal(4700m, Balance());
        }
    }
}
