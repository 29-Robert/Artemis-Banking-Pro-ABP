using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Infrastructure.Services;
using ArtemisBankingPro.Infrastructure.Settings;
using Microsoft.Extensions.Options;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using Xunit;

namespace ArtemisBankingPro.Tests.Infrastructure
{
    public class JwtServiceTests
    {
        private static JwtSettings Settings(int minutes = 60, string key = "clave-de-pruebas-de-al-menos-32-caracteres!!", string issuer = "ArtemisTests") => new()
        {
            Key = key,
            Issuer = issuer,
            Audience = "ArtemisTestsClients",
            DurationInMinutes = minutes
        };

        private static JwtService Service(JwtSettings settings) => new(Options.Create(settings));

        private static User Admin() => new()
        {
            Id = 7,
            Username = "admin",
            PasswordHash = "$2a$11$hashSecreto",
            Role = new Role { Name = "Administrador" }
        };

        [Fact]
        public void GenerateToken_ContainsUserRoleAndIssuer_ButNoSensitiveData()
        {
            var token = Service(Settings()).GenerateToken(Admin());

            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
            Assert.Equal("7", jwt.Subject);
            Assert.Equal("admin", jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.UniqueName).Value);
            Assert.Equal("Administrador", jwt.Claims.Single(c => c.Type == ClaimTypes.Role).Value);
            Assert.Equal("ArtemisTests", jwt.Issuer);
            Assert.DoesNotContain(jwt.Claims, c => c.Value.Contains("hashSecreto"));
        }

        [Fact]
        public void GenerateToken_IncludesIssueAndExpirationDates()
        {
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(Service(Settings()).GenerateToken(Admin()));

            Assert.True(Math.Abs((DateTime.UtcNow - jwt.IssuedAt).TotalSeconds) < 30);
            Assert.True(jwt.ValidTo > jwt.IssuedAt);
        }

        [Fact]
        public void GenerateToken_CommerceUser_IncludesCommerceId()
        {
            var user = Admin();
            user.Role = new Role { Name = "Comercio" };
            user.CommerceId = 42;

            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(Service(Settings()).GenerateToken(user));

            Assert.Equal("42", jwt.Claims.Single(c => c.Type == "CommerceId").Value);
        }

        [Fact]
        public void ValidateToken_OwnToken_IsValid()
        {
            var service = Service(Settings());

            Assert.True(service.ValidateToken(service.GenerateToken(Admin())));
        }

        [Fact]
        public void ValidateToken_SignedWithAnotherKey_IsInvalid()
        {
            var token = Service(Settings(key: "otra-clave-distinta-de-al-menos-32-caracteres")).GenerateToken(Admin());

            Assert.False(Service(Settings()).ValidateToken(token));
        }

        [Fact]
        public void ValidateToken_FromAnotherIssuer_IsInvalid()
        {
            var token = Service(Settings(issuer: "OtroEmisor")).GenerateToken(Admin());

            Assert.False(Service(Settings()).ValidateToken(token));
        }

        [Fact]
        public void ValidateToken_Expired_IsInvalid()
        {
            var token = Service(Settings(minutes: -5)).GenerateToken(Admin());

            Assert.False(Service(Settings()).ValidateToken(token));
        }

        [Fact]
        public void ValidateToken_Tampered_IsInvalid()
        {
            var service = Service(Settings());
            var token = service.GenerateToken(Admin());
            var tampered = token[..^4] + (token.EndsWith("AAAA") ? "BBBB" : "AAAA");

            Assert.False(service.ValidateToken(tampered));
            Assert.False(service.ValidateToken("no-es-un-jwt"));
        }
    }
}
