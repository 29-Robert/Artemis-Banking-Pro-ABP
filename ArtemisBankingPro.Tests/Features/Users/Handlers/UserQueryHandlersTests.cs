using ArtemisBankingPro.Application.Features.Users.Queries;
using ArtemisBankingPro.Application.Features.Users.Queries.GetAllUsers;
using ArtemisBankingPro.Application.Features.Users.Queries.GetCommerceUsers;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ArtemisBankingPro.Tests.Features.Users.Handlers
{
    public class UserQueryHandlersTests
    {
        private readonly Mock<IGenericRepository<User>> _users = new();

        private static User NewUser(int id, Roles role, bool active = true, int daysAgo = 0, string cedula = "00000000000") => new()
        {
            Id = id,
            Username = $"user{id}",
            FirstName = $"Nombre{id}",
            LastName = $"Apellido{id}",
            Email = $"user{id}@test.com",
            Cedula = cedula,
            RoleId = (int)role,
            IsActive = active,
            CreatedAt = DateTime.UtcNow.AddDays(-daysAgo)
        };

        private void Seed(params User[] users) => _users.Setup(r => r.GetAllAsync()).ReturnsAsync(users.ToList());

        [Fact]
        public async Task GetAllUsers_ExcludesCommerceUsers_AndOrdersNewestFirst()
        {
            Seed(NewUser(1, Roles.Administrador, daysAgo: 5), NewUser(2, Roles.Cliente, daysAgo: 1),
                 NewUser(3, Roles.Comercio), NewUser(4, Roles.Cajero, daysAgo: 3));
            var handler = new GetAllUsersQueryHandler(new ArtemisBankingPro.Application.Services.GenericService<User>(_users.Object), TestMapper.Create());

            var result = await handler.Handle(new GetAllUsersQuery(), CancellationToken.None);

            Assert.Equal(3, result.TotalRecords);
            Assert.Equal(new[] { 2, 4, 1 }, result.Data.Select(u => u.Id));
            Assert.DoesNotContain(result.Data, u => u.RoleId == (int)Roles.Comercio);
        }

        [Theory]
        [InlineData("Administrador", 1)]
        [InlineData("Cajero", 2)]
        [InlineData("Cliente", 3)]
        public async Task GetAllUsers_RoleFilter_ReturnsOnlyThatRole(string role, int roleId)
        {
            Seed(NewUser(1, Roles.Administrador), NewUser(2, Roles.Cajero), NewUser(3, Roles.Cliente), NewUser(4, Roles.Cliente));
            var handler = new GetAllUsersQueryHandler(new ArtemisBankingPro.Application.Services.GenericService<User>(_users.Object), TestMapper.Create());

            var result = await handler.Handle(new GetAllUsersQuery { RoleFilter = role }, CancellationToken.None);

            Assert.All(result.Data, u => Assert.Equal(roleId, u.RoleId));
            Assert.Equal(roleId == 3 ? 2 : 1, result.TotalRecords);
        }

        [Fact]
        public async Task GetAllUsers_Paginates()
        {
            Seed(Enumerable.Range(1, 25).Select(i => NewUser(i, Roles.Cliente, daysAgo: i)).ToArray());
            var handler = new GetAllUsersQueryHandler(new ArtemisBankingPro.Application.Services.GenericService<User>(_users.Object), TestMapper.Create());

            var result = await handler.Handle(new GetAllUsersQuery { Page = 2, PageSize = 10 }, CancellationToken.None);

            Assert.Equal(25, result.TotalRecords);
            Assert.Equal(3, result.TotalPages);
            Assert.Equal(10, result.Data.Count());
            Assert.Equal(11, result.Data.First().Id);
        }

        [Fact]
        public async Task GetAllUsers_NoUsers_ReturnsOnePageEmpty()
        {
            Seed();
            var handler = new GetAllUsersQueryHandler(new ArtemisBankingPro.Application.Services.GenericService<User>(_users.Object), TestMapper.Create());

            var result = await handler.Handle(new GetAllUsersQuery(), CancellationToken.None);

            Assert.Equal(0, result.TotalRecords);
            Assert.Equal(1, result.TotalPages);
            Assert.Empty(result.Data);
        }

        [Fact]
        public async Task GetCommerceUsers_ReturnsOnlyCommerceUsers()
        {
            Seed(NewUser(1, Roles.Administrador), NewUser(2, Roles.Comercio), NewUser(3, Roles.Comercio, active: false), NewUser(4, Roles.Cliente));
            var handler = new GetCommerceUsersQueryHandler(_users.Object, TestMapper.Create());

            var result = await handler.Handle(new GetCommerceUsersQuery(), CancellationToken.None);

            Assert.Equal(2, result.TotalRecords);
            Assert.All(result.Data, u => Assert.Equal((int)Roles.Comercio, u.RoleId));
        }

        [Fact]
        public async Task GetActiveClientsWithDebt_OnlyActiveClients_WithPendingDebt()
        {
            Seed(NewUser(1, Roles.Cliente, cedula: "40211111111"), NewUser(2, Roles.Cliente, active: false),
                 NewUser(3, Roles.Cajero), NewUser(4, Roles.Cliente, cedula: "40222222222"));
            var loans = new Mock<ILoanRepository>();
            var cards = new Mock<ICreditCardRepository>();
            loans.Setup(r => r.GetTotalActiveDebtByClientAsync(1)).ReturnsAsync(1500m);
            cards.Setup(r => r.GetTotalActiveDebtByClientAsync(1)).ReturnsAsync(500m);
            var handler = new GetActiveClientsWithDebtQueryHandler(_users.Object, loans.Object, cards.Object);

            var result = (await handler.Handle(new GetActiveClientsWithDebtQuery(), CancellationToken.None)).ToList();

            Assert.Equal(new[] { 1, 4 }, result.Select(c => c.Id));
            Assert.Equal(2000m, result.Single(c => c.Id == 1).TotalDebt);
            Assert.Equal(0m, result.Single(c => c.Id == 4).TotalDebt);
            Assert.Equal("Nombre1 Apellido1", result.Single(c => c.Id == 1).FullName);
        }

        [Fact]
        public async Task GetActiveClientsWithDebt_FiltersByCedula()
        {
            Seed(NewUser(1, Roles.Cliente, cedula: "40211111111"), NewUser(4, Roles.Cliente, cedula: "40222222222"));
            var handler = new GetActiveClientsWithDebtQueryHandler(_users.Object, new Mock<ILoanRepository>().Object, new Mock<ICreditCardRepository>().Object);

            var result = await handler.Handle(new GetActiveClientsWithDebtQuery { SearchCedula = "402222" }, CancellationToken.None);

            Assert.Equal(4, Assert.Single(result).Id);
        }
    }
}
