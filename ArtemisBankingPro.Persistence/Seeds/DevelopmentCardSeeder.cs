using System.Security.Cryptography;
using System.Text;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace ArtemisBankingPro.Persistence.Seeds
{
    /// <summary>
    /// Tarjeta de prueba para pagar con Hermes Pay en desarrollo: el CVC real de una tarjeta no se muestra a nadie.
    /// No está en una migración para que una tarjeta con CVC conocido nunca llegue a producción.
    /// </summary>
    public static class DevelopmentCardSeeder
    {
        public const string CardNumber = "4000000000000001";
        public const string Cvc = "123";

        /// <summary>Crea la tarjeta si no existe. Devuelve null si faltan el cliente o el administrador del seed.</summary>
        public static async Task<CreditCard?> SeedAsync(ApplicationDbContext dbContext)
        {
            var existing = await dbContext.CreditCards.FirstOrDefaultAsync(c => c.CardNumber == CardNumber);
            if (existing != null) return existing;

            var client = await dbContext.Users.FirstOrDefaultAsync(u => u.Username == "cliente" && u.RoleId == (int)Roles.Cliente);
            var admin = await dbContext.Users.FirstOrDefaultAsync(u => u.Username == "admin" && u.RoleId == (int)Roles.Administrador);
            if (client == null || admin == null) return null;

            var expiration = DateTime.UtcNow.AddYears(3);
            var card = new CreditCard
            {
                ClientId = client.Id,
                AdminId = admin.Id,
                CardNumber = CardNumber,
                CreditLimit = 50000m,
                CurrentDebt = 0m,
                ExpirationMonth = expiration.ToString("MM"),
                ExpirationYear = expiration.ToString("yyyy"),
                CvcHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Cvc))).ToLowerInvariant(),
                Status = "Activa"
            };
            dbContext.CreditCards.Add(card);
            await dbContext.SaveChangesAsync();
            return card;
        }
    }
}
