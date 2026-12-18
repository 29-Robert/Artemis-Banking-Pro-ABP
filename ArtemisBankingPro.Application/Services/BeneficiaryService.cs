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
        private readonly ILogger<BeneficiaryService> _logger;
        private readonly IBeneficiaryRepository _beneficiaryRepository;
        private readonly ISavingsAccountRepository _accountRepository;
        private readonly ITransactionRepository _transactionRepository;
        private readonly IEmailService _emailService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IUserRepository _userRepository;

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
            _transactionRepository = transactionRepository;
            _emailService = emailService;
            _unitOfWork = unitOfWork;
            _userRepository = userRepository;
            _logger = logger ?? NullLogger<BeneficiaryService>.Instance;
        }

        public async Task<BeneficiaryDto> AddBeneficiaryAsync(int clientId, CreateBeneficiaryDto dto)
        {
            var targetAccount = await _accountRepository.GetByAccountNumberAsync(dto.AccountNumber);
            if (targetAccount == null)
                throw new BusinessException("La cuenta del beneficiario no existe.");

            if (targetAccount.Status == AccountStatus.Cancelada)
                throw new BusinessException("La cuenta del beneficiario se encuentra cancelada.");

            if (targetAccount.UserId == clientId)
                throw new BusinessException("No puedes agregarte a ti mismo como beneficiario.");

            var existing = await _beneficiaryRepository.GetByClientAsync(clientId);
            foreach (var b in existing)
            {
                if (b.BeneficiaryAccountNumber == dto.AccountNumber)
                    throw new BusinessException("Ya tienes a este beneficiario registrado.");
            }

            var beneficiary = new Beneficiary
            {
                ClientId = clientId,
                BeneficiaryAccountNumber = dto.AccountNumber,
                Alias = dto.Alias,
                CreatedAt = DateTime.UtcNow
            };

            await _beneficiaryRepository.AddAsync(beneficiary);
            await _beneficiaryRepository.SaveChangesAsync();
            _logger.LogInformation("Beneficiario AGREGADO. Cliente: {ClientId}, Cuenta beneficiaria: {Account}", clientId, beneficiary.BeneficiaryAccountNumber);

            return new BeneficiaryDto
            {
                Id = beneficiary.Id,
                AccountNumber = beneficiary.BeneficiaryAccountNumber,
                Alias = beneficiary.Alias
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

        public async Task TransferToBeneficiaryAsync(ExpressTransactionDto dto, int clientId)
        {
            if (dto.Amount <= 0)
                throw new BusinessException("El monto a transferir debe ser mayor que cero.");

            if (dto.SourceAccountNumber == dto.DestinationAccountNumber)
                throw new BusinessException("La cuenta origen y destino no pueden ser la misma.");

            var beneficiaries = await _beneficiaryRepository.GetByClientAsync(clientId);
            if (!beneficiaries.Any(b => b.BeneficiaryAccountNumber == dto.DestinationAccountNumber))
                throw new BusinessException("La cuenta de destino no está registrada como uno de sus beneficiarios.");

            await _unitOfWork.BeginTransactionAsync();
            try
            {
                var srcAcc = await _accountRepository.GetByAccountNumberAsync(dto.SourceAccountNumber);
                if (srcAcc == null || srcAcc.UserId != clientId)
                    throw new BusinessException("La cuenta de origen no existe o no le pertenece.");

                if (srcAcc.Status == AccountStatus.Cancelada)
                    throw new BusinessException("La cuenta de origen se encuentra cancelada.");

                if (srcAcc.IsBlocked)
                    throw new BusinessException("La cuenta de origen se encuentra bloqueada.");

                if (srcAcc.Balance - srcAcc.BlockedAmount < dto.Amount)
                    throw new BusinessException("Fondos insuficientes en la cuenta de origen.");

                var srcUser = await _userRepository.GetByIdAsync(srcAcc.UserId);
                if (srcUser == null || !srcUser.IsActive)
                    throw new BusinessException("El usuario de la cuenta de origen no se encuentra activo.");

                var tgtAcc = await _accountRepository.GetByAccountNumberAsync(dto.DestinationAccountNumber);
                if (tgtAcc == null)
                    throw new BusinessException("La cuenta de destino no existe.");

                if (tgtAcc.Status == AccountStatus.Cancelada)
                    throw new BusinessException("La cuenta de destino se encuentra cancelada.");

                if (tgtAcc.IsBlocked)
                    throw new BusinessException("La cuenta de destino se encuentra bloqueada.");

                var tgtUser = await _userRepository.GetByIdAsync(tgtAcc.UserId);
                if (tgtUser == null || !tgtUser.IsActive)
                    throw new BusinessException("El usuario de la cuenta de destino no se encuentra activo.");

                srcAcc.Balance -= dto.Amount;
                tgtAcc.Balance += dto.Amount;

                await _accountRepository.UpdateAsync(srcAcc);
                await _accountRepository.UpdateAsync(tgtAcc);

                var debitTx = new Transaction
                {
                    AccountNumber = dto.SourceAccountNumber,
                    Type = TransactionType.Debito,
                    Amount = dto.Amount,
                    Status = TransactionStatus.Aprobada,
                    Description = $"Transferencia a beneficiario hacia cuenta {dto.DestinationAccountNumber}",
                    CreatedAt = DateTime.UtcNow
                };
                await _transactionRepository.AddAsync(debitTx);

                var creditTx = new Transaction
                {
                    AccountNumber = dto.DestinationAccountNumber,
                    Type = TransactionType.Credito,
                    Amount = dto.Amount,
                    Status = TransactionStatus.Aprobada,
                    Description = $"Transferencia de beneficiario recibida desde cuenta {dto.SourceAccountNumber}",
                    CreatedAt = DateTime.UtcNow
                };
                await _transactionRepository.AddAsync(creditTx);

                await _unitOfWork.CommitAsync();
                _logger.LogInformation("Transferencia a beneficiario REALIZADA. Cliente: {ClientId}, Origen: {Source}, Destino: {Destination}, Monto: RD$ {Amount:N2}", clientId, dto.SourceAccountNumber, dto.DestinationAccountNumber, dto.Amount);

                try
                {
                    string body = $"Hola,\nSe ha realizado una transferencia a uno de tus beneficiarios registrados.\n" +
                                  $"Cuenta origen: {dto.SourceAccountNumber}\n" +
                                  $"Cuenta destino: {dto.DestinationAccountNumber}\n" +
                                  $"Monto transferido: RD$ {dto.Amount:N2}\n" +
                                  $"Fecha: {DateTime.Now:dd/MM/yyyy HH:mm:ss}\n";
                    await _emailService.SendNotificationEmailAsync(srcUser.Email ?? "soporte@artemisbanking.com", "Transferencia a Beneficiario Realizada", body);
                }
                catch (Exception emailEx)
                {
                    _logger.LogWarning(emailEx, "No se pudo enviar el correo de notificación de transferencia a beneficiario.");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Transferencia a beneficiario revertida. Origen: {Source}, Destino: {Destination}, Monto: RD$ {Amount:N2}", dto.SourceAccountNumber, dto.DestinationAccountNumber, dto.Amount);
                await _unitOfWork.RollbackAsync();
                throw;
            }
        }
    }
}
