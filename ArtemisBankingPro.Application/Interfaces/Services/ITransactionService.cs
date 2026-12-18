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
        Task ExpressTransactionAsync(ExpressTransactionDto dto, int clientId);

        Task<AccountResponseDto> OwnAccountTransferAsync(OwnAccountTransferDto dto, string clientId);
    }
}
