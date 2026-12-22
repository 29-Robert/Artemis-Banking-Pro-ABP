using ArtemisBankingPro.Domain.Interfaces.Repositories;
using MediatR;
using System.Threading;
using System.Threading.Tasks;

namespace ArtemisBankingPro.Application.Features.CreditCard.Queries
{
    public class GetClientCreditCardQueryHandler(ICreditCardRepository creditCardRepository)
        : IRequestHandler<GetClientCreditCardQuery, Domain.Entities.CreditCard?>
    {
        public async Task<Domain.Entities.CreditCard?> Handle(GetClientCreditCardQuery request, CancellationToken cancellationToken)
        {
            var card = await creditCardRepository.GetByIdWithDetailsAsync(request.CardId);
            return card?.ClientId == request.ClientId ? card : null;
        }
    }
}
