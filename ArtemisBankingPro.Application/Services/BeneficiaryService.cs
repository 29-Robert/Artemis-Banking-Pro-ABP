using ArtemisBankingPro.Application.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Application.DTOs.Beneficiaries;
using ArtemisBankingPro.Application.DTOs.Transactions;
using ArtemisBankingPro.Application.Interfaces.Repositories;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ArtemisBankingPro.Application.Services
{
    public class BeneficiaryService : IBeneficiaryService
    {
        private static readonly ClientTransferTexts TransferTexts = new(
            Description: "Transferencia a beneficiario",
            InvalidDestination: "La cuenta del beneficiario no se encuentra disponible.",
            InsufficientFunds: "No dispone de fondos suficientes para realizar esta transacción.");

        private readonly ILogger<BeneficiaryService> _logger;
        private readonly IBeneficiaryRepository _beneficiaryRepository;
        private readonly ISavingsAccountRepository _accountRepository;
        private readonly ClientTransferProcessor _clientTransfers;

        public BeneficiaryService(
            IBeneficiaryRepository beneficiaryRepository,
            ISavingsAccountRepository accountRepository,
            ITransactionRepository transactionRepository,
            IEmailService emailService,
            IUnitOfWork unitOfWork,
            IUserRepository userRepository,
            ILogger<BeneficiaryService>? logger = null)
        {
            _beneficiaryRepository = beneficiaryRepository;
            _accountRepository = accountRepository;
            _logger = logger ?? NullLogger<BeneficiaryService>.Instance;
            _clientTransfers = new ClientTransferProcessor(accountRepository, transactionRepository, emailService, unitOfWork, userRepository, _logger);
        }

        public async Task<BeneficiaryDto> AddBeneficiaryAsync(int clientId, CreateBeneficiaryDto dto)
        {
            var targetAccount = await _accountRepository.GetByAccountNumberAsync(dto.AccountNumber);
            if (targetAccount == null)
                throw new BusinessException("El número de cuenta ingresado no corresponde a una cuenta válida.");

            if (targetAccount.Status == AccountStatus.Cancelada)
                throw new BusinessException("No puede agregar una cuenta cancelada como beneficiario.");

            if (targetAccount.UserId == clientId)
                throw new BusinessException("No puede agregar una cuenta propia como beneficiario. Utilice la opción Transferencia para mover fondos entre sus cuentas.");

            var existing = await _beneficiaryRepository.GetByClientAsync(clientId);
            foreach (var b in existing)
            {
                if (b.BeneficiaryAccountNumber == dto.AccountNumber)
                    throw new BusinessException("Esta cuenta ya se encuentra registrada como beneficiario.");
            }

            var beneficiary = new Beneficiary
            {
                ClientId = clientId,
                BeneficiaryAccountNumber = dto.AccountNumber,
                // El nombre siempre es el del titular de la cuenta; el cliente no lo escribe.
                Alias = $"{targetAccount.User?.FirstName} {targetAccount.User?.LastName}".Trim(),
                CreatedAt = DateTime.UtcNow
            };

            await _beneficiaryRepository.AddAsync(beneficiary);
            await _beneficiaryRepository.SaveChangesAsync();
            _logger.LogInformation("Beneficiario AGREGADO. Cliente: {ClientId}, Cuenta beneficiaria: {Account}", clientId, beneficiary.BeneficiaryAccountNumber);

            return new BeneficiaryDto
            {
                Id = beneficiary.Id,
                AccountNumber = beneficiary.BeneficiaryAccountNumber,
                FirstName = targetAccount.User?.FirstName ?? string.Empty,
                LastName = targetAccount.User?.LastName ?? string.Empty
            };
        }

        public async Task RemoveBeneficiaryAsync(int id, int clientId)
        {
            var beneficiary = await _beneficiaryRepository.GetByIdAsync(id);
            if (beneficiary == null || beneficiary.ClientId != clientId)
                throw new BusinessException("El beneficiario no existe.");

            await _beneficiaryRepository.DeleteAsync(beneficiary);
            await _beneficiaryRepository.SaveChangesAsync();
            _logger.LogInformation("Beneficiario ELIMINADO. Cliente: {ClientId}, Beneficiario ID: {BeneficiaryId}", clientId, id);
        }

        public async Task<string?> TransferToBeneficiaryAsync(ExpressTransactionDto dto, int clientId)
        {
            await EnsureIsBeneficiaryAsync(dto.DestinationAccountNumber, clientId);
            return await _clientTransfers.ExecuteAsync(dto, clientId, TransferTexts);
        }

        public async Task<TransferPreviewDto> PreviewTransferAsync(ExpressTransactionDto dto, int clientId, bool registerRejection)
        {
            await EnsureIsBeneficiaryAsync(dto.DestinationAccountNumber, clientId);
            return await _clientTransfers.PreviewAsync(dto, clientId, TransferTexts, registerRejection);
        }

        private async Task EnsureIsBeneficiaryAsync(string accountNumber, int clientId)
        {
            var beneficiaries = await _beneficiaryRepository.GetByClientAsync(clientId);
            if (!beneficiaries.Any(b => b.BeneficiaryAccountNumber == accountNumber))
                throw new BusinessException("La cuenta de destino no está registrada como uno de sus beneficiarios.");
        }
    }
}
