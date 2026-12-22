using ArtemisBankingPro.WebApi;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ArtemisBankingPro.Tests
{
    /// <summary>
    /// Levanta la API para los tests de integración. La clave JWT ya no está en appsettings,
    /// así que se configura aquí una clave solo de pruebas.
    /// </summary>
    public class ApiFactory : WebApplicationFactory<Program>
    {
        public const string TestJwtKey = "clave-solo-para-tests-de-integracion-0123456789";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("JwtSettings:Key", TestJwtKey);
            // Los tests no deben escribir en la base de datos local.
            builder.UseSetting("SeedTestCard", "false");
        }
    }
}
