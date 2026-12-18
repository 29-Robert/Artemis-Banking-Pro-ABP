using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Persistence.Contexts;
using ArtemisBankingPro.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ArtemisBankingPro.Tests.Repositories
{
  
    public class CreditCardRepositoryTests
    {
        private static ApplicationDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }

        [Fact]
        public async Task GetByCardNumberAsync_ConNumeroExistente_DeberiaDevolverLaTarjeta()
        {
            await using var context = CreateContext();
            context.CreditCards.Add(new CreditCard
            {
                ClientId = 1,
                CardNumber = "1234567890123456",
                Status = "Activa",
                AdminId = 1,
                CreditLimit = 10000m
            });
            await context.SaveChangesAsync();

            var repository = new CreditCardRepository(context);

            var result = await repository.GetByCardNumberAsync("1234567890123456");

            Assert.NotNull(result);
            Assert.Equal(10000m, result.CreditLimit);
        }

        [Fact]
        public async Task GetByCardNumberAsync_ConNumeroInexistente_DeberiaDevolverNull()
        {
            await using var context = CreateContext();
            var repository = new CreditCardRepository(context);

            var result = await repository.GetByCardNumberAsync("0000000000000000");

            Assert.Null(result);
        }

        [Fact]
        public async Task HasActiveCreditCardAsync_ConTarjetaActiva_DeberiaDevolverTrue()
        {
            await using var context = CreateContext();
            context.CreditCards.Add(new CreditCard { ClientId = 1, CardNumber = "1111222233334444", Status = "Activa", AdminId = 1 });
            await context.SaveChangesAsync();

            var repository = new CreditCardRepository(context);

            Assert.True(await repository.HasActiveCreditCardAsync(1));
        }

        [Fact]
        public async Task HasActiveCreditCardAsync_ConSoloTarjetasCanceladas_DeberiaDevolverFalse()
        {
            await using var context = CreateContext();
            context.CreditCards.Add(new CreditCard { ClientId = 1, CardNumber = "5555666677778888", Status = "Cancelada", AdminId = 1 });
            await context.SaveChangesAsync();

            var repository = new CreditCardRepository(context);

            Assert.False(await repository.HasActiveCreditCardAsync(1));
        }

        [Fact]
        public async Task GetTotalActiveDebtByClientAsync_DeberiaSumarSoloTarjetasActivasDelCliente()
        {
            await using var context = CreateContext();

            context.CreditCards.Add(new CreditCard { ClientId = 1, CardNumber = "1000000000000001", Status = "Activa", AdminId = 1, CurrentDebt = 500m });
            context.CreditCards.Add(new CreditCard { ClientId = 1, CardNumber = "1000000000000002", Status = "Activa", AdminId = 1, CurrentDebt = 300m });
            context.CreditCards.Add(new CreditCard { ClientId = 1, CardNumber = "1000000000000003", Status = "Cancelada", AdminId = 1, CurrentDebt = 0m });
            context.CreditCards.Add(new CreditCard { ClientId = 2, CardNumber = "1000000000000004", Status = "Activa", AdminId = 1, CurrentDebt = 9999m }); // otro cliente
            await context.SaveChangesAsync();

            var repository = new CreditCardRepository(context);

            var total = await repository.GetTotalActiveDebtByClientAsync(1);

         
            Assert.Equal(800m, total);
        }

        [Fact]
        public async Task GetTotalActiveDebtSystemWideAsync_DeberiaSumarTarjetasActivasDeClientesActivos()
        {
            await using var context = CreateContext();

            context.Users.Add(new User { Id = 1, Username = "c1", IsActive = true });
            context.Users.Add(new User { Id = 2, Username = "c2", IsActive = true });
            context.Users.Add(new User { Id = 3, Username = "c3", IsActive = false });
            context.CreditCards.Add(new CreditCard { ClientId = 1, CardNumber = "2000000000000001", Status = "Activa", AdminId = 1, CurrentDebt = 100m });
            context.CreditCards.Add(new CreditCard { ClientId = 2, CardNumber = "2000000000000002", Status = "Activa", AdminId = 1, CurrentDebt = 200m });
            context.CreditCards.Add(new CreditCard { ClientId = 2, CardNumber = "2000000000000003", Status = "Cancelada", AdminId = 1, CurrentDebt = 5000m });
            // El promedio del sistema se divide entre clientes activos: la deuda de un inactivo no cuenta.
            context.CreditCards.Add(new CreditCard { ClientId = 3, CardNumber = "2000000000000004", Status = "Activa", AdminId = 1, CurrentDebt = 900m });
            await context.SaveChangesAsync();

            var repository = new CreditCardRepository(context);

            var total = await repository.GetTotalActiveDebtSystemWideAsync();

            Assert.Equal(300m, total);
        }

        [Fact]
        public async Task SearchAsync_PorDefecto_()
        {
            await using var context = CreateContext();

            
            var client = new User { Id = 1, Cedula = "40200000001", FirstName = "John", LastName = "Doe" };
            context.Users.Add(client);

            context.CreditCards.Add(new CreditCard { ClientId = 1, CardNumber = "3000000000000001", Status = "Activa", AdminId = 1, CreatedAt = DateTime.UtcNow.AddDays(-2) });
            context.CreditCards.Add(new CreditCard { ClientId = 1, CardNumber = "3000000000000002", Status = "Activa", AdminId = 1, CreatedAt = DateTime.UtcNow });
            context.CreditCards.Add(new CreditCard { ClientId = 1, CardNumber = "3000000000000003", Status = "Cancelada", AdminId = 1, CreatedAt = DateTime.UtcNow });
            await context.SaveChangesAsync();

            var repository = new CreditCardRepository(context);

            var (items, totalCount) = await repository.SearchAsync(cedula: null, status: null, pageNumber: 1, pageSize: 20);

            Assert.Equal(2, totalCount);
            Assert.Equal("3000000000000002", items.First().CardNumber);
        }

        [Fact]
        public async Task SearchAsync_ConEstadoTodas_DeberiaIncluirActivasYCanceladas()
        {
            await using var context = CreateContext();

            var client = new User { Id = 1, Cedula = "40200000001", FirstName = "John", LastName = "Doe" };
            context.Users.Add(client);

            context.CreditCards.Add(new CreditCard { ClientId = 1, CardNumber = "4000000000000001", Status = "Activa", AdminId = 1 });
            context.CreditCards.Add(new CreditCard { ClientId = 1, CardNumber = "4000000000000002", Status = "Cancelada", AdminId = 1 });
            await context.SaveChangesAsync();

            var repository = new CreditCardRepository(context);

            
            var (items, totalCount) = await repository.SearchAsync(cedula: null, status: "Todas", pageNumber: 1, pageSize: 20);

            Assert.Equal(2, totalCount);
        }

        [Fact]
        public async Task SearchAsync_ConPageSizeMenorQueElTotal_DeberiaPaginarCorrectamente()
        {
            await using var context = CreateContext();

            var client = new User { Id = 1, Cedula = "40200000001", FirstName = "John", LastName = "Doe" };
            context.Users.Add(client);

            for (var i = 1; i <= 25; i++)
            {
                context.CreditCards.Add(new CreditCard
                {
                    ClientId = 1,
                    CardNumber = $"500000000000{i:D4}",
                    Status = "Activa",
                    AdminId = 1,
                    CreatedAt = DateTime.UtcNow.AddMinutes(-i)
                });
            }
            await context.SaveChangesAsync();

            var repository = new CreditCardRepository(context);

            var (items, totalCount) = await repository.SearchAsync(cedula: null, status: null, pageNumber: 1, pageSize: 20);

            Assert.Equal(25, totalCount);
            Assert.Equal(20, items.Count);
        }
    }
}
