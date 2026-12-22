using ArtemisBankingPro.Application.DTOs.Transactions;
using ArtemisBankingPro.Application.Interfaces.Services;
using MediatR;
using System.Threading;
using System.Threading.Tasks;

namespace ArtemisBankingPro.Application.Features.Accounts.Commands
{
    public class PreviewTransferCommandHandler(ITransactionService transactionService, IBeneficiaryService beneficiaryService)
        : IRequestHandler<PreviewTransferCommand, TransferPreviewDto>
    {
        public Task<TransferPreviewDto> Handle(PreviewTransferCommand request, CancellationToken cancellationToken)
        {
            if (request.IsOwnAccount)
            {
                return transactionService.PreviewOwnAccountAsync(new OwnAccountTransferDto
                {
                    SourceAccountNumber = request.SourceAccountNumber,
                    DestinationAccountNumber = request.DestinationAccountNumber,
                    Amount = request.Amount
                }, request.ClientId, request.RegisterRejection);
            }

            var dto = new ExpressTransactionDto
            {
                SourceAccountNumber = request.SourceAccountNumber,
                DestinationAccountNumber = request.DestinationAccountNumber,
                Amount = request.Amount
            };

            return request.IsBeneficiary
                ? beneficiaryService.PreviewTransferAsync(dto, request.ClientId, request.RegisterRejection)
                : transactionService.PreviewExpressAsync(dto, request.ClientId, request.RegisterRejection);
        }
    }
}
