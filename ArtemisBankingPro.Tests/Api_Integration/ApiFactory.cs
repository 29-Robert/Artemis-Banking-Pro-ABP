using ArtemisBankingPro.Persistence.Contexts;
using ArtemisBankingPro.WebApi;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ArtemisBankingPro.Tests
{
    /// <summary>
    /// Levanta la API para los tests de integración con una clave JWT solo de pruebas y una base de datos
    /// SQLite en memoria: los tests no dependen de SQL Server ni leen o modifican la base de datos local.
    /// </summary>
    public class ApiFactory : WebApplicationFactory<Program>
    {
        public const string TestJwtKey = "clave-solo-para-tests-de-integracion-0123456789";

        private readonly SqliteConnection _connection = new("DataSource=:memory:");

        public ApiFactory()
        {
            _connection.Open();
            using var context = new ApplicationDbContext(
                new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
            context.Database.EnsureCreated();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("JwtSettings:Key", TestJwtKey);
            builder.UseSetting("SeedTestCard", "false");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) _connection.Dispose();
        }
    }
}
