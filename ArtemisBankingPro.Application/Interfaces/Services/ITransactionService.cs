using ArtemisBankingPro.Application.DTOs.Account;
using ArtemisBankingPro.Application.DTOs.Transactions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


namespace ArtemisBankingPro.Application.Interfaces.Services
{
    public interface ITransactionService
    {
        /// <summary>Devuelve un aviso si algún correo no se pudo enviar; si no, null.</summary>
        Task<string?> ExpressTransactionAsync(ExpressTransactionDto dto, int clientId);

        /// <summary>Valida la transacción sin mover dinero, para la pantalla de confirmación.</summary>
        Task<TransferPreviewDto> PreviewExpressAsync(ExpressTransactionDto dto, int clientId, bool registerRejection);

        /// <summary>Valida la transferencia entre cuentas propias sin mover dinero.</summary>
        Task<TransferPreviewDto> PreviewOwnAccountAsync(OwnAccountTransferDto dto, int clientId, bool registerRejection);

        Task<AccountResponseDto> OwnAccountTransferAsync(OwnAccountTransferDto dto, string clientId);
    }
}
