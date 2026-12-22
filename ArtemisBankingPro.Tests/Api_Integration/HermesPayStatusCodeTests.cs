using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ArtemisBankingPro.Application.DTOs.HermesPay;
using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Application.Features.HermesPay.Commands;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace ArtemisBankingPro.Tests
{
    /// <summary>Códigos HTTP de /pay/process-payment con la API real y MediatR simulado (sin base de datos).</summary>
    public class HermesPayStatusCodeTests : IClassFixture<ApiFactory>
    {
        private readonly ApiFactory _factory;

        public HermesPayStatusCodeTests(ApiFactory factory) => _factory = factory;

        private async Task<HttpResponseMessage> PayAsync(Mock<IMediator> mediator)
        {
            var app = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton(mediator.Object)));
            var client = app.CreateClient();
            using var scope = app.Services.CreateScope();
            var token = scope.ServiceProvider.GetRequiredService<IJwtService>().GenerateToken(new User
            {
                Id = 4, Username = "comercio", RoleId = 4, CommerceId = 1, Role = new Role { Id = 4, Name = "Comercio" }
            });
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            return await client.PostAsJsonAsync("/pay/process-payment/1", new ProcessPaymentRequestDto
            {
                CardNumber = "1234567812345678", ExpirationMonth = "05", ExpirationYear = (DateTime.UtcNow.Year + 2).ToString(),
                Cvc = "123", Amount = 100m, Description = "Prueba"
            });
        }

        [Fact]
        public async Task RejectedPayment_Returns400WithReason()
        {
            var mediator = new Mock<IMediator>();
            mediator.Setup(m => m.Send(It.IsAny<ProcessPaymentCommand>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new TransactionResponseDto { Status = TransactionStatus.Rechazada, ErrorMessage = "Motivo del rechazo." });

            var response = await PayAsync(mediator);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("Motivo del rechazo.", (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
        }

        [Fact]
        public async Task UnknownCard_Returns400_AndUnknownCommerce_Returns404()
        {
            var unknownCard = new Mock<IMediator>();
            unknownCard.Setup(m => m.Send(It.IsAny<ProcessPaymentCommand>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new BusinessException("La tarjeta no existe."));
            var unknownCommerce = new Mock<IMediator>();
            unknownCommerce.Setup(m => m.Send(It.IsAny<ProcessPaymentCommand>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new KeyNotFoundException("El comercio no existe."));

            Assert.Equal(HttpStatusCode.BadRequest, (await PayAsync(unknownCard)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await PayAsync(unknownCommerce)).StatusCode);
        }

        [Fact]
        public async Task ApprovedPayment_Returns200()
        {
            var mediator = new Mock<IMediator>();
            mediator.Setup(m => m.Send(It.IsAny<ProcessPaymentCommand>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new TransactionResponseDto { Status = TransactionStatus.Aprobada });

            Assert.Equal(HttpStatusCode.OK, (await PayAsync(mediator)).StatusCode);
        }
    }
}
