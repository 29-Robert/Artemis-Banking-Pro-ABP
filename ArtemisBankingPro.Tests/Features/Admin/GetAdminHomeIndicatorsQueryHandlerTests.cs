using ArtemisBankingPro.Application.Features.Admin.Queries;
using ArtemisBankingPro.Application.Interfaces.Repositories;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using LoanEntity = ArtemisBankingPro.Domain.Entities.Loan;

namespace ArtemisBankingPro.Tests.Features.Admin
{
    public class GetAdminHomeIndicatorsQueryHandlerTests
    {
        private readonly Mock<ITransactionRepository> _transactions = new();
        private readonly Mock<IGenericRepository<User>> _users = new();
        private readonly Mock<ISavingsAccountRepository> _accounts = new();
        private readonly Mock<ILoanRepository> _loans = new();
        private readonly Mock<ICreditCardRepository> _cards = new();

        public GetAdminHomeIndicatorsQueryHandlerTests()
        {
            _transactions.Setup(r => r.GetAllApprovedAsync()).ReturnsAsync(new List<Transaction>());
            _users.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<User>());
            _accounts.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<SavingsAccount>());
            _loans.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<LoanEntity>());
            _cards.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<CreditCard>());
        }

        private GetAdminHomeIndicatorsQueryHandler Handler() =>
            new(_transactions.Object, _users.Object, _accounts.Object, _loans.Object, _cards.Object);

        private static Transaction Tx(string description, TransactionType type = TransactionType.Debito, int daysAgo = 0) => new()
        {
            Description = description,
            Type = type,
            Status = TransactionStatus.Aprobada,
            CreatedAt = DateTime.UtcNow.AddDays(-daysAgo)
        };

        [Fact]
        public async Task Payments_IncludeCashierAndClientPayments_ButNotOtherMovements()
        {
            _transactions.Setup(r => r.GetAllApprovedAsync()).ReturnsAsync(new List<Transaction>
            {
                Tx("PAGO A TARJETA 1234"),                         // cajero, hoy
                Tx("PAGO A PRÉSTAMO 123456789", daysAgo: 3),       // cajero, otro día
                Tx("Pago de tarjeta de crédito propia 4111"),     // cliente, hoy
                Tx("Pago de préstamo propio 123456789", daysAgo: 2), // cliente, otro día
                Tx("DEPÓSITO", TransactionType.Credito),
                Tx("RETIRO"),
                Tx("Transferencia Express"),
                Tx("Avance de efectivo desde tarjeta 4111", TransactionType.Credito),
            });

            var result = await Handler().Handle(new GetAdminHomeDataQuery(), CancellationToken.None);

            Assert.Equal(8, result.TotalTransactionsHistorical);
            Assert.Equal(6, result.TotalTransactionsToday);
            Assert.Equal(4, result.TotalPaymentsHistorical);
            Assert.Equal(2, result.TotalPaymentsToday);
        }

        [Fact]
        public async Task Clients_And_ActiveProducts_AreCountedPerSpec()
        {
            _users.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<User>
            {
                new() { Id = 1, RoleId = (int)Roles.Cliente, IsActive = true },
                new() { Id = 2, RoleId = (int)Roles.Cliente, IsActive = true },
                new() { Id = 3, RoleId = (int)Roles.Cliente, IsActive = false },
                new() { Id = 4, RoleId = (int)Roles.Cajero, IsActive = true },
            });
            _accounts.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<SavingsAccount>
            {
                new() { Status = AccountStatus.Activa, IsPrincipal = true },
                new() { Status = AccountStatus.Activa, IsPrincipal = false },
                new() { Status = AccountStatus.Cancelada },
            });
            _loans.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<LoanEntity> { new() { Status = "Activo" }, new() { Status = "Completado" } });
            _cards.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<CreditCard> { new() { Status = "Activa" }, new() { Status = "Cancelada" } });
            _loans.Setup(r => r.GetTotalActiveDebtSystemWideAsync()).ReturnsAsync(3000m);
            _cards.Setup(r => r.GetTotalActiveDebtSystemWideAsync()).ReturnsAsync(1000m);

            var result = await Handler().Handle(new GetAdminHomeDataQuery(), CancellationToken.None);

            Assert.Equal(2, result.ActiveClients);
            Assert.Equal(1, result.InactiveClients);
            Assert.Equal(4, result.ActiveFinancialProducts); // 2 cuentas + 1 préstamo + 1 tarjeta
            Assert.Equal(2000m, result.AverageDebtPerClient); // 4000 / 2 clientes activos
        }

        [Fact]
        public async Task NoActiveClients_AverageDebtIsZero()
        {
            _loans.Setup(r => r.GetTotalActiveDebtSystemWideAsync()).ReturnsAsync(5000m);

            var result = await Handler().Handle(new GetAdminHomeDataQuery(), CancellationToken.None);

            Assert.Equal(0m, result.AverageDebtPerClient);
        }
    }
}
