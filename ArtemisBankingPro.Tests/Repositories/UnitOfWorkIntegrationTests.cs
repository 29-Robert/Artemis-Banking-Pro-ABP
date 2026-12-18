using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading.Tasks;
using Xunit;

namespace ArtemisBankingPro.Tests.Repositories
{
    /// <summary>
    /// UnitOfWork contra SQLite real: lo usan las transferencias para que débito y crédito
    /// se guarden juntos o no se guarde ninguno.
    /// </summary>
    public class UnitOfWorkIntegrationTests : IntegrationTestBase
    {
        private async Task<SavingsAccount> NewAccountAsync(string number, decimal balance)
        {
            var user = new User { FirstName = "Cliente", LastName = number, Cedula = number, Username = "u" + number, Email = number + "@test.com", RoleId = 3, IsActive = true };
            DbContext.Users.Add(user);
            await DbContext.SaveChangesAsync();
            var account = new SavingsAccount { AccountNumber = number, Balance = balance, Status = AccountStatus.Activa, UserId = user.Id };
            DbContext.SavingsAccounts.Add(account);
            await DbContext.SaveChangesAsync();
            return account;
        }

        private async Task<decimal> ReloadBalanceAsync(string number)
        {
            DbContext.ChangeTracker.Clear();
            return (await DbContext.SavingsAccounts.SingleAsync(a => a.AccountNumber == number)).Balance;
        }

        [Fact]
        public async Task Commit_PersistsAllChangesTogether()
        {
            var src = await NewAccountAsync("700000001", 1000m);
            var dst = await NewAccountAsync("700000002", 0m);
            var uow = new UnitOfWork(DbContext);

            await uow.BeginTransactionAsync();
            src.Balance -= 250m;
            dst.Balance += 250m;
            await uow.CommitAsync();

            Assert.Equal(750m, await ReloadBalanceAsync("700000001"));
            Assert.Equal(250m, await ReloadBalanceAsync("700000002"));
        }

        [Fact]
        public async Task Rollback_DiscardsChangesAlreadySavedInsideTheTransaction()
        {
            var src = await NewAccountAsync("700000003", 1000m);
            var uow = new UnitOfWork(DbContext);

            await uow.BeginTransactionAsync();
            src.Balance -= 400m;
            await uow.SaveChangesAsync();   // guardado dentro de la transacción
            await uow.RollbackAsync();

            Assert.Equal(1000m, await ReloadBalanceAsync("700000003"));
        }

        [Fact]
        public async Task Commit_WhenDatabaseRejectsAChange_RollsBackEverything_AndRethrows()
        {
            var src = await NewAccountAsync("700000004", 1000m);
            var uow = new UnitOfWork(DbContext);

            await uow.BeginTransactionAsync();
            src.Balance -= 300m;
            await uow.SaveChangesAsync();
            // Cuenta de un usuario que no existe: viola la clave foránea.
            DbContext.SavingsAccounts.Add(new SavingsAccount { AccountNumber = "700000099", Balance = 300m, Status = AccountStatus.Activa, UserId = 999999 });

            await Assert.ThrowsAsync<DbUpdateException>(() => uow.CommitAsync());

            Assert.Equal(1000m, await ReloadBalanceAsync("700000004"));
            Assert.False(await DbContext.SavingsAccounts.AnyAsync(a => a.AccountNumber == "700000099"));
        }

        [Fact]
        public async Task BeginTwice_ReusesTheSameTransaction()
        {
            var src = await NewAccountAsync("700000005", 1000m);
            var uow = new UnitOfWork(DbContext);

            await uow.BeginTransactionAsync();
            await uow.BeginTransactionAsync(); // no debe lanzar ni abrir una segunda transacción
            src.Balance = 1;
            await uow.CommitAsync();

            Assert.Equal(1m, await ReloadBalanceAsync("700000005"));
            Assert.Null(DbContext.Database.CurrentTransaction);
        }
    }
}
