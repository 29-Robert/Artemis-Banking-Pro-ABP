using ArtemisBankingPro.Application.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Application.DTOs.Account;
using ArtemisBankingPro.Application.DTOs.Transactions;
using ArtemisBankingPro.Application.Interfaces.Repositories;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using System;
using System.Threading.Tasks;

namespace ArtemisBankingPro.Application.Services
{
    public class TransactionService : ITransactionService
    {
        private readonly ILogger<TransactionService> _logger;
        private readonly ISavingsAccountRepository _accountRepository;
        private readonly ITransactionRepository _transactionRepository;
        private readonly IEmailService _emailService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IUserRepository _userRepository;

        public TransactionService(
            ISavingsAccountRepository accountRepository,
            ITransactionRepository transactionRepository,
            IEmailService emailService,
            IUnitOfWork unitOfWork,
            IUserRepository userRepository,
            ILogger<TransactionService>? logger = null)
        {
            _accountRepository = accountRepository;
            _transactionRepository = transactionRepository;
            _emailService = emailService;
            _unitOfWork = unitOfWork;
            _userRepository = userRepository;
            _logger = logger ?? NullLogger<TransactionService>.Instance;
        }

        public async Task ExpressTransactionAsync(ExpressTransactionDto dto, int clientId)
        {
            if (dto.Amount <= 0) throw new BusinessException("El monto a transferir debe ser mayor que cero.");
            if (dto.SourceAccountNumber == dto.DestinationAccountNumber) throw new BusinessException("La cuenta de origen y destino no pueden ser la misma.");

            await _unitOfWork.BeginTransactionAsync();
            try
            {
                var srcAcc = await _accountRepository.GetByAccountNumberAsync(dto.SourceAccountNumber);
                if (srcAcc == null || srcAcc.UserId != clientId) throw new BusinessException("La cuenta de origen no existe o no le pertenece.");
                if (srcAcc.Status == AccountStatus.Cancelada) throw new BusinessException("Operación denegada. La cuenta de origen se encuentra cancelada.");
                if (srcAcc.IsBlocked) throw new BusinessException("La cuenta de origen se encuentra bloqueada.");
                if (srcAcc.Balance - srcAcc.BlockedAmount < dto.Amount) throw new BusinessException("Fondos insuficientes en la cuenta de origen.");

                var srcUser = await _userRepository.GetByIdAsync(srcAcc.UserId);
                if (srcUser == null || !srcUser.IsActive) throw new BusinessException("El usuario de la cuenta de origen no se encuentra activo.");

                var tgtAcc = await _accountRepository.GetByAccountNumberAsync(dto.DestinationAccountNumber);
                if (tgtAcc == null) throw new BusinessException("La cuenta de destino no existe.");
                if (tgtAcc.Status == AccountStatus.Cancelada) throw new BusinessException("Operación denegada. La cuenta de destino se encuentra cancelada.");
                if (tgtAcc.IsBlocked) throw new BusinessException("La cuenta de destino se encuentra bloqueada.");

                var tgtUser = await _userRepository.GetByIdAsync(tgtAcc.UserId);
                if (tgtUser == null || !tgtUser.IsActive) throw new BusinessException("El usuario de la cuenta de destino no se encuentra activo.");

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
                    Description = "Transferencia Express",
                    RelatedEntity = dto.DestinationAccountNumber,
                    CreatedAt = DateTime.UtcNow
                };
                await _transactionRepository.AddAsync(debitTx);

                var creditTx = new Transaction
                {
                    AccountNumber = dto.DestinationAccountNumber,
                    Type = TransactionType.Credito,
                    Amount = dto.Amount,
                    Status = TransactionStatus.Aprobada,
                    Description = "Transferencia Express",
                    RelatedEntity = dto.SourceAccountNumber,
                    CreatedAt = DateTime.UtcNow
                };
                await _transactionRepository.AddAsync(creditTx);

                await _unitOfWork.CommitAsync();
                _logger.LogInformation("Transferencia express REALIZADA. Cliente: {ClientId}, Origen: {Source}, Destino: {Destination}, Monto: RD$ {Amount:N2}", clientId, dto.SourceAccountNumber, dto.DestinationAccountNumber, dto.Amount);

                try
                {
                    string body = $"Hola,\nSe ha realizado una transferencia Express desde tu cuenta propia.\n" +
                                  $"Cuenta de ahorro: {dto.SourceAccountNumber}\n" +
                                  $"Cuenta de destino: {dto.DestinationAccountNumber}\n" +
                                  $"Monto transferido: RD$ {dto.Amount:N2}\n" +
                                  $"Fecha: {DateTime.Now:dd/MM/yyyy HH:mm:ss}\n";
                    
                    string emailOrigen = srcUser.Email ?? "soporte@artemisbanking.com";
                    await _emailService.SendNotificationEmailAsync(emailOrigen, "Transferencia Express Realizada", body);
                }
                catch (Exception emailEx)
                {
                    _logger.LogWarning(emailEx, "No se pudo enviar el correo de notificación de transferencia express.");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Transferencia express revertida. Origen: {Source}, Destino: {Destination}, Monto: RD$ {Amount:N2}", dto.SourceAccountNumber, dto.DestinationAccountNumber, dto.Amount);
                await _unitOfWork.RollbackAsync();
                throw;
            }
        }

        public async Task<AccountResponseDto> OwnAccountTransferAsync(OwnAccountTransferDto dto, string clientId)
        {
            int idCliente = int.Parse(clientId);

            if (dto.SourceAccountNumber == dto.DestinationAccountNumber)
            {
                await LogRejectedTransactionAsync(dto.SourceAccountNumber, dto.Amount, "La cuenta de origen y la cuenta de destino no pueden ser la misma.");
                return new AccountResponseDto { IsSuccess = false, Message = "La cuenta de origen y la cuenta de destino no pueden ser la misma." };
            }

            if (dto.Amount <= 0)
            {
                await LogRejectedTransactionAsync(dto.SourceAccountNumber, dto.Amount, "El monto a transferir debe ser mayor que cero.");
                return new AccountResponseDto { IsSuccess = false, Message = "El monto a transferir debe ser mayor que cero." };
            }

            var activeAccountsCount = await _accountRepository.CountActiveAccountsByClientIdAsync(idCliente);
            if (activeAccountsCount < 2)
            {
                return new AccountResponseDto { IsSuccess = false, Message = "Debe tener al menos dos cuentas de ahorro activas para realizar una transferencia entre cuentas." };
            }

            var sourceAccount = await _accountRepository.GetByAccountNumberAsync(dto.SourceAccountNumber);
            var destAccount = await _accountRepository.GetByAccountNumberAsync(dto.DestinationAccountNumber);

            if (sourceAccount == null || sourceAccount.UserId != idCliente || destAccount == null || destAccount.UserId != idCliente)
            {
                return new AccountResponseDto { IsSuccess = false, Message = "Las cuentas seleccionadas no son válidas o no le pertenecen." };
            }

            if (sourceAccount.Status == AccountStatus.Cancelada || destAccount.Status == AccountStatus.Cancelada)
            {
                return new AccountResponseDto { IsSuccess = false, Message = "Operación denegada. Una o ambas cuentas se encuentran canceladas." };
            }

            if (sourceAccount.IsBlocked || destAccount.IsBlocked)
            {
                return new AccountResponseDto { IsSuccess = false, Message = "Operación denegada. Una o ambas cuentas se encuentran bloqueadas." };
            }

            var user = await _userRepository.GetByIdAsync(idCliente);
            if (user == null || !user.IsActive)
            {
                return new AccountResponseDto { IsSuccess = false, Message = "El usuario de la cuenta no se encuentra activo." };
            }

            if (sourceAccount.Balance - sourceAccount.BlockedAmount < dto.Amount)
            {
                await LogRejectedTransactionAsync(dto.SourceAccountNumber, dto.Amount, "No dispone del monto requerido en la cuenta seleccionada.");
                return new AccountResponseDto { IsSuccess = false, Message = "No dispone del monto requerido en la cuenta seleccionada." };
            }

            await _unitOfWork.BeginTransactionAsync();
            try
            {
                sourceAccount.Balance -= dto.Amount;
                destAccount.Balance += dto.Amount;

                await _accountRepository.UpdateAsync(sourceAccount);
                await _accountRepository.UpdateAsync(destAccount);

                var debitTransaction = new Transaction
                {
                    AccountNumber = sourceAccount.AccountNumber,
                    Type = TransactionType.Debito,
                    Amount = dto.Amount,
                    Status = TransactionStatus.Aprobada,
                    Description = "Transferencia Express",
                    RelatedEntity = destAccount.AccountNumber,
                    CreatedAt = DateTime.UtcNow
                };
                await _transactionRepository.AddAsync(debitTransaction);

                var creditTransaction = new Transaction
                {
                    AccountNumber = destAccount.AccountNumber,
                    Type = TransactionType.Credito,
                    Amount = dto.Amount,
                    Status = TransactionStatus.Aprobada,
                    Description = "Transferencia Express",
                    RelatedEntity = sourceAccount.AccountNumber,
                    CreatedAt = DateTime.UtcNow
                };
                await _transactionRepository.AddAsync(creditTransaction);

                await _unitOfWork.CommitAsync();
                _logger.LogInformation("Transferencia entre cuentas propias REALIZADA. Cliente: {ClientId}, Origen: {Source}, Destino: {Destination}, Monto: RD$ {Amount:N2}", clientId, dto.SourceAccountNumber, dto.DestinationAccountNumber, dto.Amount);

                try
                {
                    string maskSource = dto.SourceAccountNumber.Substring(dto.SourceAccountNumber.Length - 4);
                    string maskDest = dto.DestinationAccountNumber.Substring(dto.DestinationAccountNumber.Length - 4);

                    string body = $"Hola,\nSe ha realizado una transferencia entre sus cuentas de ahorro.\n" +
                                  $"Cuenta origen terminada en: {maskSource}\n" +
                                  $"Cuenta destino terminada en: {maskDest}\n" +
                                  $"Monto transferido: RD${dto.Amount}\n" +
                                  $"Fecha y hora: {DateTime.Now:dd/MM/yyyy HH:mm:ss}\n" +
                                  $"Si usted no reconoce esta operación, comuníquese con la entidad bancaria.";

                    string emailDestino = sourceAccount.User?.Email ?? destAccount.User?.Email;

                    if (!string.IsNullOrEmpty(emailDestino))
                    {
                        await _emailService.SendNotificationEmailAsync(emailDestino, "Transferencia entre cuentas realizada", body);
                    }

                    return new AccountResponseDto { IsSuccess = true, Message = "Transferencia realizada con éxito." };
                }
                catch (Exception emailEx)
                {
                    _logger.LogWarning(emailEx, "No se pudo enviar el correo de notificación de transferencia entre cuentas propias.");
                    return new AccountResponseDto { IsSuccess = true, Message = "La transferencia fue realizada correctamente, pero no fue posible enviar el correo de notificación." };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Transferencia entre cuentas propias revertida. Origen: {Source}, Destino: {Destination}, Monto: RD$ {Amount:N2}", dto.SourceAccountNumber, dto.DestinationAccountNumber, dto.Amount);
                await _unitOfWork.RollbackAsync();
                throw;
            }
        }

        private async Task LogRejectedTransactionAsync(string sourceAccountNumber, decimal amount, string reason)
        {
            var sourceAccount = await _accountRepository.GetByAccountNumberAsync(sourceAccountNumber);
            if (sourceAccount != null)
            {
                var rejectedTransaction = new Transaction
                {
                    AccountNumber = sourceAccount.AccountNumber,
                    Type = TransactionType.Debito,
                    Amount = amount,
                    Status = TransactionStatus.Rechazada,
                    Description = reason,
                    CreatedAt = DateTime.UtcNow
                };
                await _transactionRepository.AddAsync(rejectedTransaction);
                await _transactionRepository.SaveChangesAsync();
                _logger.LogWarning("Transacción RECHAZADA. Cuenta: {Account}, Monto: RD$ {Amount:N2}, Razón: {Reason}", sourceAccountNumber, amount, reason);
            }
        }
    }
}