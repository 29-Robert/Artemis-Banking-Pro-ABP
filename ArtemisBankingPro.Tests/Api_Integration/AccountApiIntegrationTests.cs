using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace ArtemisBankingPro.Tests
{
    /// <summary>
    /// Contrato de seguridad y del Account Controller de la API según el enunciado.
    /// Ninguno de estos casos llega a la base de datos.
    /// </summary>
    public class AccountApiIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly HttpClient _client;

        public AccountApiIntegrationTests(WebApplicationFactory<Program> factory)
        {
            _client = factory.CreateClient();
        }

        [Fact]
        public async Task ProtectedEndpoint_WithoutToken_Returns401ProblemDetailsWithMessage()
        {
            var response = await _client.GetAsync("/api/users");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
            Assert.Equal("No tiene autorización para acceder a este recurso.", problem!.Detail);
        }

        [Fact]
        public async Task Response_EchoesCorrelationIdHeader()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/api/users");
            request.Headers.Add("X-Correlation-ID", "prueba-correlacion-1");

            var response = await _client.SendAsync(request);

            Assert.True(response.Headers.TryGetValues("X-Correlation-ID", out var values));
            Assert.Equal("prueba-correlacion-1", Assert.Single(values));
        }

        [Fact]
        public async Task ProtectedEndpoint_WithInvalidToken_Returns401()
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/api/users");
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "token-invalido");

            var response = await _client.SendAsync(request);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task RegisterEndpoint_NoLongerExists()
        {
            var response = await _client.PostAsJsonAsync("/api/account/register", new { username = "x", password = "y", roleId = 1 });

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task Login_UsesAccountRouteWithoutApiPrefix_AndReturns400WhenFieldsMissing()
        {
            var response = await _client.PostAsJsonAsync("/account/login", new { userName = "", password = "" });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task GetResetToken_WithoutUserName_Returns400()
        {
            var response = await _client.PostAsJsonAsync("/account/get-reset-token", new { userName = "" });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task ResetPassword_WithoutUserId_Returns400()
        {
            var response = await _client.PostAsJsonAsync("/account/reset-password", new
            {
                token = "abc",
                password = "123P@$$word!",
                confirmPassword = "123P@$$word!"
            });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }
}
