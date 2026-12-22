using ArtemisBankingPro.Application.DTOs.Transactions;
using MediatR;

namespace ArtemisBankingPro.Application.Features.Accounts.Commands
{
    /// <summary>
    /// Valida una transferencia del cliente (propia, express o a beneficiario) antes de la pantalla de confirmación y devuelve
    /// el titular de la cuenta destino. No mueve dinero.
    /// </summary>
    public class PreviewTransferCommand : IRequest<TransferPreviewDto>
    {
        public string SourceAccountNumber { get; set; } = string.Empty;
        public string DestinationAccountNumber { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public int ClientId { get; set; }
        public bool IsBeneficiary { get; set; }
        public bool IsOwnAccount { get; set; }

        /// <summary>Registrar el intento como RECHAZADO en la cuenta origen si no hay fondos.</summary>
        public bool RegisterRejection { get; set; }
    }
}
