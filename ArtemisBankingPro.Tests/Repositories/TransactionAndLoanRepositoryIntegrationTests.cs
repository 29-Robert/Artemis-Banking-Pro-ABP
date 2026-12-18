using ArtemisBankingPro.Domain.Common;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace ArtemisBankingPro.Tests.Repositories
{
    /// <summary>Consultas de TransactionRepository, LoanRepository y UserRepository contra SQLite real.</summary>
    public class TransactionAndLoanRepositoryIntegrationTests : IntegrationTestBase
    {
        private const int AdminId = 1; // usuario sembrado por el DbContext

        private async Task<User> NewClientAsync(string cedula, bool active = true)
        {
            var user = new User { FirstName = "Cliente", LastName = cedula, Cedula = cedula, Username = "u" + cedula, Email = cedula + "@test.com", RoleId = 3, IsActive = active };
            DbContext.Users.Add(user);
            await DbContext.SaveChangesAsync();
            return user;
        }

        private async Task<string> NewAccountAsync(string number)
        {
            var client = await NewClientAsync("c" + number);
            DbContext.SavingsAccounts.Add(new SavingsAccount { AccountNumber = number, Balance = 0m, Status = AccountStatus.Activa, UserId = client.Id });
            await DbContext.SaveChangesAsync();
            return number;
        }

        private static Transaction Tx(string account, decimal amount, DateTime createdAt, TransactionStatus status = TransactionStatus.Aprobada, int? cashierId = null) => new()
        {
            AccountNumber = account,
            Amount = amount,
            Type = TransactionType.Debito,
            Status = status,
            Description = "prueba",
            CreatedAt = createdAt,
            PerformedByUserId = cashierId
        };

        // El DbContext pone CreatedAt = ahora al insertar: la fecha deseada se fija después.
        private async Task SetCreatedAtAsync(BaseEntity entity, DateTime createdAt)
        {
            entity.CreatedAt = createdAt;
            await DbContext.SaveChangesAsync();
        }

        private async Task<Loan> NewLoanAsync(int clientId, string number, string status, DateTime createdAt, params (decimal pending, string state)[] installments)
        {
            var loan = new Loan { ClientId = clientId, AdminId = AdminId, LoanNumber = number, CapitalAmount = 10000m, TermInMonths = installments.Length, AnnualInterestRate = 10m, Status = status, CreatedAt = createdAt };
            for (var i = 0; i < installments.Length; i++)
                loan.Installments.Add(new LoanInstallment { InstallmentNumber = i + 1, DueDate = createdAt.AddMonths(i + 1), InstallmentAmount = 1000m, PendingInstallmentAmount = installments[i].pending, PaymentStatus = installments[i].state });
            DbContext.Loans.Add(loan);
            await DbContext.SaveChangesAsync();
            await SetCreatedAtAsync(loan, createdAt);
            return loan;
        }

        // ---------------- TransactionRepository

        [Fact]
        public async Task GetPagedByAccount_FiltersByAccount_NewestFirst_AndPaginates()
        {
            var account = await NewAccountAsync("710000001");
            var other = await NewAccountAsync("710000002");
            var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var txs = Enumerable.Range(0, 5).Select(i => Tx(account, i + 1, start)).ToList();
            DbContext.Transactions.AddRange(txs);
            DbContext.Transactions.Add(Tx(other, 99, start));
            await DbContext.SaveChangesAsync();
            for (var i = 0; i < txs.Count; i++) await SetCreatedAtAsync(txs[i], start.AddDays(i));
            var repo = new TransactionRepository(DbContext);

            var page1 = (await repo.GetPagedByAccountAsync(account, 1, 2)).ToList();
            var page3 = (await repo.GetPagedByAccountAsync(account, 3, 2)).ToList();

            Assert.Equal(new[] { 5m, 4m }, page1.Select(t => t.Amount));
            Assert.Equal(new[] { 1m }, page3.Select(t => t.Amount));
        }

        [Fact]
        public async Task AddCrossEntry_SavesDebitAndCreditTogether()
        {
            var a = await NewAccountAsync("710000003");
            var b = await NewAccountAsync("710000004");
            var repo = new TransactionRepository(DbContext);

            await repo.AddCrossEntryAsync(Tx(a, 100, DateTime.UtcNow), Tx(b, 100, DateTime.UtcNow));

            DbContext.ChangeTracker.Clear();
            Assert.Equal(2, await DbContext.Transactions.CountAsync(t => t.AccountNumber == a || t.AccountNumber == b));
        }

        [Fact]
        public async Task GetAllApproved_ExcludesRejected()
        {
            var a = await NewAccountAsync("710000005");
            DbContext.Transactions.AddRange(Tx(a, 1, DateTime.UtcNow), Tx(a, 2, DateTime.UtcNow, TransactionStatus.Rechazada));
            await DbContext.SaveChangesAsync();

            var approved = await new TransactionRepository(DbContext).GetAllApprovedAsync();

            Assert.Single(approved, t => t.AccountNumber == a);
            Assert.DoesNotContain(approved, t => t.Status == TransactionStatus.Rechazada);
        }

        [Fact]
        public async Task GetByPerformedUserAndDateRange_OnlyThatCashierInsideTheRange()
        {
            var a = await NewAccountAsync("710000006");
            var day = new DateTime(2026, 3, 10, 15, 0, 0, DateTimeKind.Utc);
            var txs = new[]
            {
                (Tx(a, 1, day, cashierId: 2), day),
                (Tx(a, 2, day, cashierId: 2), day.AddHours(10)),  // 11/03 01:00 UTC = 10/03 9 p. m. en RD
                (Tx(a, 3, day, cashierId: 2), day.AddDays(1)),    // otro día
                (Tx(a, 4, day, cashierId: 1), day)                // otro usuario
            };
            DbContext.Transactions.AddRange(txs.Select(t => t.Item1));
            await DbContext.SaveChangesAsync();
            foreach (var (tx, date) in txs) await SetCreatedAtAsync(tx, date);

            // Rango [10/03 04:00 UTC, 11/03 04:00 UTC): el día 10 en República Dominicana.
            var from = new DateTime(2026, 3, 10, 4, 0, 0, DateTimeKind.Utc);
            var result = await new TransactionRepository(DbContext).GetByPerformedUserAndDateRangeAsync(2, from, from.AddDays(1));

            Assert.Equal(new[] { 1m, 2m }, result.Select(t => t.Amount).OrderBy(x => x));
        }

        // ---------------- LoanRepository

        [Fact]
        public async Task ClientDebt_IncludesPendingAndPartialInstallments_OfActiveLoansOnly()
        {
            var client = await NewClientAsync("40200000001");
            await NewLoanAsync(client.Id, "800000001", "Activo", DateTime.UtcNow,
                (0m, "Pagada"), (400m, "Parcial"), (1000m, "Pendiente"));
            await NewLoanAsync(client.Id, "800000002", "Completado", DateTime.UtcNow, (0m, "Pagada"));

            var debt = await new LoanRepository(DbContext).GetTotalActiveDebtByClientAsync(client.Id);

            Assert.Equal(1400m, debt);
        }

        [Fact]
        public async Task SystemWideDebt_UsesPendingAmounts_AndIgnoresInactiveClients()
        {
            var active = await NewClientAsync("40200000002");
            var inactive = await NewClientAsync("40200000003", active: false);
            await NewLoanAsync(active.Id, "800000003", "Activo", DateTime.UtcNow, (500m, "Pendiente"), (1000m, "Pendiente"));
            await NewLoanAsync(inactive.Id, "800000004", "Activo", DateTime.UtcNow, (7000m, "Pendiente"));

            var debt = await new LoanRepository(DbContext).GetTotalActiveDebtSystemWideAsync();

            // Antes sumaba el capital original (10000 por préstamo) de todos los clientes.
            Assert.Equal(1500m, debt);
        }

        [Fact]
        public async Task Search_WithoutStatus_ShowsActiveFirst_ThenCompleted_NewestFirstInEachGroup()
        {
            var client = await NewClientAsync("40200000004");
            var t0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            await NewLoanAsync(client.Id, "810000001", "Completado", t0.AddDays(10), (0m, "Pagada"));
            await NewLoanAsync(client.Id, "810000002", "Activo", t0.AddDays(1), (100m, "Pendiente"));
            await NewLoanAsync(client.Id, "810000003", "Activo", t0.AddDays(5), (100m, "Pendiente"));
            await NewLoanAsync(client.Id, "810000004", "Completado", t0.AddDays(2), (0m, "Pagada"));

            var (items, total) = await new LoanRepository(DbContext).SearchAsync(client.Cedula, null, 1, 20);

            Assert.Equal(4, total);
            Assert.Equal(new[] { "810000003", "810000002", "810000001", "810000004" }, items.Select(l => l.LoanNumber));
        }

        [Fact]
        public async Task Search_ByStatus_FiltersCompleted()
        {
            var client = await NewClientAsync("40200000005");
            await NewLoanAsync(client.Id, "820000001", "Completado", DateTime.UtcNow, (0m, "Pagada"));
            await NewLoanAsync(client.Id, "820000002", "Activo", DateTime.UtcNow, (100m, "Pendiente"));

            var (items, _) = await new LoanRepository(DbContext).SearchAsync(client.Cedula, "Completado", 1, 20);

            Assert.Equal("820000001", Assert.Single(items).LoanNumber);
        }

        [Fact]
        public async Task GetByLoanNumber_IgnoresSurroundingSpaces_AndLoadsInstallments()
        {
            var client = await NewClientAsync("40200000006");
            await NewLoanAsync(client.Id, "830000001", "Activo", DateTime.UtcNow, (100m, "Pendiente"), (100m, "Pendiente"));
            DbContext.ChangeTracker.Clear();

            var loan = await new LoanRepository(DbContext).GetByLoanNumberAsync(" 830000001 ");

            Assert.NotNull(loan);
            Assert.Equal(2, loan.Installments.Count);
        }

        [Fact]
        public async Task HasActiveLoan_OnlyTrueForActiveStatus()
        {
            var withActive = await NewClientAsync("40200000007");
            var withCompleted = await NewClientAsync("40200000008");
            await NewLoanAsync(withActive.Id, "840000001", "Activo", DateTime.UtcNow, (100m, "Pendiente"));
            await NewLoanAsync(withCompleted.Id, "840000002", "Completado", DateTime.UtcNow, (0m, "Pagada"));
            var repo = new LoanRepository(DbContext);

            Assert.True(await repo.HasActiveLoanAsync(withActive.Id));
            Assert.False(await repo.HasActiveLoanAsync(withCompleted.Id));
        }

        // ---------------- UserRepository

        [Fact]
        public async Task UserRepository_LookupsIncludeRole()
        {
            var client = await NewClientAsync("40200000009");
            DbContext.ChangeTracker.Clear();
            var repo = new UserRepository(DbContext);

            var byUsername = await repo.GetByUsernameAsync(client.Username);
            var byCedula = await repo.GetByCedulaAsync("40200000009");
            var byId = await repo.GetByIdAsync(client.Id);

            Assert.Equal("Cliente", byUsername!.Role!.Name);
            Assert.Equal(client.Id, byCedula.Id);
            Assert.NotNull(byId.Role);
            Assert.Null(await repo.GetByUsernameAsync("no-existe"));
        }
    }
}
