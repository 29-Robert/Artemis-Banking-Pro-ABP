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
        private static readonly ClientTransferTexts ExpressTexts = new(
            Description: "Transacción express",
            InvalidDestination: "El número de cuenta ingresado no corresponde a una cuenta válida.",
            InsufficientFunds: "El monto ingresado excede el saldo disponible de la cuenta seleccionada.");

        private readonly ClientTransferProcessor _clientTransfers;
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
            _clientTransfers = new ClientTransferProcessor(accountRepository, transactionRepository, emailService, unitOfWork, userRepository, _logger);
        }

        public Task<string?> ExpressTransactionAsync(ExpressTransactionDto dto, int clientId) =>
            _clientTransfers.ExecuteAsync(dto, clientId, ExpressTexts);

        public Task<TransferPreviewDto> PreviewExpressAsync(ExpressTransactionDto dto, int clientId, bool registerRejection) =>
            _clientTransfers.PreviewAsync(dto, clientId, ExpressTexts, registerRejection);

        public async Task<AccountResponseDto> OwnAccountTransferAsync(OwnAccountTransferDto dto, string clientId)
        {
            int idCliente = int.Parse(clientId);

            if (dto.SourceAccountNumber == dto.DestinationAccountNumber)
            {
                await LogRejectedTransactionAsync(dto.SourceAccountNumber, dto.Amount, "La cuenta de origen y la cuenta de destino no pueden ser la misma.", dto.DestinationAccountNumber);
                return new AccountResponseDto { IsSuccess = false, Message = "La cuenta de origen y la cuenta de destino no pueden ser la misma." };
            }

            if (dto.Amount <= 0)
            {
                await LogRejectedTransactionAsync(dto.SourceAccountNumber, dto.Amount, "El monto a transferir debe ser mayor que cero.", dto.DestinationAccountNumber);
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
                await LogRejectedTransactionAsync(dto.SourceAccountNumber, dto.Amount, "No dispone del monto requerido en la cuenta seleccionada.", dto.DestinationAccountNumber);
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
                    Description = "Transferencia entre cuentas propias",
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
                    Description = "Transferencia entre cuentas propias",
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

        private async Task LogRejectedTransactionAsync(string sourceAccountNumber, decimal amount, string reason, string destinationAccountNumber)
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
                    RelatedEntity = destinationAccountNumber,
                    CreatedAt = DateTime.UtcNow
                };
                await _transactionRepository.AddAsync(rejectedTransaction);
                await _transactionRepository.SaveChangesAsync();
                _logger.LogWarning("Transacción RECHAZADA. Cuenta: {Account}, Monto: RD$ {Amount:N2}, Razón: {Reason}", sourceAccountNumber, amount, reason);
            }
        }
    }
}