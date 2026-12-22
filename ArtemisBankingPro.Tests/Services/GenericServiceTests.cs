using ArtemisBankingPro.Application.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Persistence.Repositories;
using Xunit;

namespace ArtemisBankingPro.Tests.Services
{
    public class GenericServiceTests : IntegrationTestBase
    {
        [Fact]
        public async Task ReadsAnyEntity_ThroughTheGenericRepository()
        {
            var service = new GenericService<Role>(new GenericRepository<Role>(DbContext));

            Assert.Equal(4, (await service.GetAllAsync()).Count);
            Assert.Equal("Administrador", (await service.GetByIdAsync(1)).Name);
            Assert.Null(await service.GetByIdAsync(999));
        }
    }
}
