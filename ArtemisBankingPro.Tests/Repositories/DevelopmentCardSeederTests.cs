using System.Security.Cryptography;
using System.Text;
using ArtemisBankingPro.Persistence.Seeds;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ArtemisBankingPro.Tests.Repositories
{
    public class DevelopmentCardSeederTests : IntegrationTestBase
    {
        [Fact]
        public async Task Seed_CreatesActiveCardOfTheSeedClient_WithHashedCvc()
        {
            await DevelopmentCardSeeder.SeedAsync(DbContext);

            var card = await DbContext.CreditCards.Include(c => c.Client).SingleAsync();
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(DevelopmentCardSeeder.Cvc))).ToLower();
            Assert.Equal(16, card.CardNumber.Length);
            Assert.Equal("cliente", card.Client!.Username);
            Assert.Equal("Activa", card.Status);
            Assert.Equal(hash, card.CvcHash);
        }

        [Fact]
        public async Task Seed_Twice_DoesNotDuplicateTheCard()
        {
            await DevelopmentCardSeeder.SeedAsync(DbContext);
            await DevelopmentCardSeeder.SeedAsync(DbContext);

            Assert.Equal(1, await DbContext.CreditCards.CountAsync());
        }
    }
}
