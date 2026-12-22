using MediatR;

namespace ArtemisBankingPro.Application.Features.CreditCard.Queries
{
    /// <summary>
    /// Tarjeta de un cliente, buscada por Id para no exponer su número en la URL.
    /// Devuelve null si no existe o si pertenece a otro cliente.
    /// </summary>
    public class GetClientCreditCardQuery : IRequest<Domain.Entities.CreditCard?>
    {
        public int CardId { get; set; }
        public int ClientId { get; set; }
    }
}
