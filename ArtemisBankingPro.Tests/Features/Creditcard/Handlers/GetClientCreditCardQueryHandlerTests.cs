using ArtemisBankingPro.Application.Features.CreditCard.Queries;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using Moq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ArtemisBankingPro.Tests.Features.Creditcard.Handlers
{
    public class GetClientCreditCardQueryHandlerTests
    {
        [Theory]
        [InlineData(5, 10, true)]   // propia
        [InlineData(5, 11, false)]  // de otro cliente
        [InlineData(6, 10, false)]  // no existe
        public async Task Handle_OnlyReturnsTheClientsOwnCard(int cardId, int clientId, bool found)
        {
            var repo = new Mock<ICreditCardRepository>();
            repo.Setup(r => r.GetByIdWithDetailsAsync(5)).ReturnsAsync(new Domain.Entities.CreditCard { Id = 5, ClientId = 10 });

            var card = await new GetClientCreditCardQueryHandler(repo.Object)
                .Handle(new GetClientCreditCardQuery { CardId = cardId, ClientId = clientId }, CancellationToken.None);

            Assert.Equal(found, card != null);
        }
    }
}
