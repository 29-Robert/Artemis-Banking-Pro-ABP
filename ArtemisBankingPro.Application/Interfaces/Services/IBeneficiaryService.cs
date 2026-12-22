using ArtemisBankingPro.Application.DTOs.Beneficiaries;
using ArtemisBankingPro.Application.DTOs.Transactions;
using System.Threading.Tasks;

namespace ArtemisBankingPro.Application.Interfaces.Services
{
    public interface IBeneficiaryService
    {
        Task<BeneficiaryDto> AddBeneficiaryAsync(int clientId, CreateBeneficiaryDto dto);
        Task RemoveBeneficiaryAsync(int id, int clientId);

        /// <summary>Devuelve un aviso si algún correo no se pudo enviar; si no, null.</summary>
        Task<string?> TransferToBeneficiaryAsync(ExpressTransactionDto dto, int clientId);

        /// <summary>Valida la transferencia sin mover dinero, para la pantalla de confirmación.</summary>
        Task<TransferPreviewDto> PreviewTransferAsync(ExpressTransactionDto dto, int clientId, bool registerRejection);
    }
}
