using ArtemisBankingPro.Application.Common;
using ArtemisBankingPro.Application.DTOs.Transactions;
using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Application.Interfaces.Repositories;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace ArtemisBankingPro.Application.Services
{
    /// <summary>Textos que cambian entre una transacción express y una a beneficiario.</summary>
    internal sealed record ClientTransferTexts(string Description, string InvalidDestination, string InsufficientFunds);

    /// <summary>
    /// Transferencia de un cliente a la cuenta de otra persona. La usan la transacción express y la de
    /// beneficiarios: las reglas, el registro y los correos son los mismos; solo cambian los textos.
    /// </summary>
    internal sealed class ClientTransferProcessor(
        ISavingsAccountRepository accountRepository,
        ITransactionRepository transactionRepository,
        IEmailService emailService,
        IUnitOfWork unitOfWork,
        IUserRepository userRepository,
        ILogger logger)
    {
        private const string EmailWarning =
            "La transacción fue realizada correctamente, pero no fue posible enviar una o más notificaciones por correo.";

        private sealed record Parties(SavingsAccount Source, User SourceUser, SavingsAccount Target, User TargetUser);

        /// <summary>Valida sin mover dinero. Con <paramref name="registerRejection"/>, deja constancia de la falta de fondos.</summary>
        public async Task<TransferPreviewDto> PreviewAsync(ExpressTransactionDto dto, int clientId, ClientTransferTexts texts, bool registerRejection)
        {
            ValidateRequest(dto);
            var parties = await LoadPartiesAsync(dto, clientId, texts);

            if (!HasFunds(parties.Source, dto.Amount))
            {
                if (registerRejection) await RegisterRejectionAsync(dto, texts);
                throw new BusinessException(texts.InsufficientFunds);
            }

            return new TransferPreviewDto
            {
                DestinationHolderFullName = $"{parties.TargetUser.FirstName} {parties.TargetUser.LastName}".Trim()
            };
        }

        /// <summary>Ejecuta la transferencia. Devuelve un aviso si algún correo no se pudo enviar; si no, null.</summary>
        public async Task<string?> ExecuteAsync(ExpressTransactionDto dto, int clientId, ClientTransferTexts texts)
        {
            ValidateRequest(dto);

            Parties parties;
            var insufficientFunds = false;
            var createdAt = DateTime.UtcNow;

            await unitOfWork.BeginTransactionAsync();
            try
            {
                parties = await LoadPartiesAsync(dto, clientId, texts);
                insufficientFunds = !HasFunds(parties.Source, dto.Amount);
                if (insufficientFunds) throw new BusinessException(texts.InsufficientFunds);

                parties.Source.Balance -= dto.Amount;
                parties.Target.Balance += dto.Amount;
                await accountRepository.UpdateAsync(parties.Source);
                await accountRepository.UpdateAsync(parties.Target);

                await transactionRepository.AddAsync(new Transaction
                {
                    AccountNumber = dto.SourceAccountNumber,
                    Type = TransactionType.Debito,
                    Amount = dto.Amount,
                    Status = TransactionStatus.Aprobada,
                    Description = texts.Description,
                    RelatedEntity = dto.DestinationAccountNumber,
                    CreatedAt = createdAt
                });
                await transactionRepository.AddAsync(new Transaction
                {
                    AccountNumber = dto.DestinationAccountNumber,
                    Type = TransactionType.Credito,
                    Amount = dto.Amount,
                    Status = TransactionStatus.Aprobada,
                    Description = texts.Description,
                    RelatedEntity = dto.SourceAccountNumber,
                    CreatedAt = createdAt
                });

                await unitOfWork.CommitAsync();
            }
            catch (Exception ex)
            {
                await unitOfWork.RollbackAsync();
                if (insufficientFunds)
                    await RegisterRejectionAsync(dto, texts);
                else
                    logger.LogError(ex, "{Operation} revertida. Origen: {Source}, Destino: {Destination}, Monto: RD$ {Amount:N2}", texts.Description, dto.SourceAccountNumber, dto.DestinationAccountNumber, dto.Amount);
                throw;
            }

            logger.LogInformation("{Operation} REALIZADA. Cliente: {ClientId}, Origen: {Source}, Destino: {Destination}, Monto: RD$ {Amount:N2}", texts.Description, clientId, dto.SourceAccountNumber, dto.DestinationAccountNumber, dto.Amount);

            return await NotifyAsync(dto, parties, createdAt) ? null : EmailWarning;
        }

        private static void ValidateRequest(ExpressTransactionDto dto)
        {
            if (dto.Amount <= 0)
                throw new BusinessException("El monto a transferir debe ser mayor que cero.");
            if (dto.SourceAccountNumber == dto.DestinationAccountNumber)
                throw new BusinessException("La cuenta destino no puede ser la misma cuenta de origen.");
        }

        private static bool HasFunds(SavingsAccount account, decimal amount) =>
            account.Balance - account.BlockedAmount >= amount;

        private async Task<Parties> LoadPartiesAsync(ExpressTransactionDto dto, int clientId, ClientTransferTexts texts)
        {
            var source = await accountRepository.GetByAccountNumberAsync(dto.SourceAccountNumber);
            if (source == null || source.UserId != clientId)
                throw new BusinessException("La cuenta de origen no existe o no le pertenece.");
            if (source.Status != AccountStatus.Activa)
                throw new BusinessException("La cuenta de origen se encuentra cancelada.");
            if (source.IsBlocked)
                throw new BusinessException("La cuenta de origen se encuentra bloqueada.");

            var sourceUser = await userRepository.GetByIdAsync(source.UserId);
            if (sourceUser == null || !sourceUser.IsActive)
                throw new BusinessException("El usuario de la cuenta de origen no se encuentra activo.");

            // Un solo mensaje para la cuenta destino: el estado de una cuenta ajena no se le revela al cliente.
            var target = await accountRepository.GetByAccountNumberAsync(dto.DestinationAccountNumber);
            if (target == null || target.Status != AccountStatus.Activa || target.IsBlocked)
                throw new BusinessException(texts.InvalidDestination);

            var targetUser = await userRepository.GetByIdAsync(target.UserId);
            if (targetUser == null || !targetUser.IsActive)
                throw new BusinessException(texts.InvalidDestination);

            return new Parties(source, sourceUser, target, targetUser);
        }

        private async Task RegisterRejectionAsync(ExpressTransactionDto dto, ClientTransferTexts texts)
        {
            await transactionRepository.AddAsync(new Transaction
            {
                AccountNumber = dto.SourceAccountNumber,
                Type = TransactionType.Debito,
                Amount = dto.Amount,
                Status = TransactionStatus.Rechazada,
                Description = $"{texts.Description}: fondos insuficientes",
                RelatedEntity = dto.DestinationAccountNumber,
                CreatedAt = DateTime.UtcNow
            });
            await transactionRepository.SaveChangesAsync();
            logger.LogWarning("{Operation} RECHAZADA por fondos insuficientes. Origen: {Source}, Destino: {Destination}, Monto: RD$ {Amount:N2}", texts.Description, dto.SourceAccountNumber, dto.DestinationAccountNumber, dto.Amount);
        }

        private async Task<bool> NotifyAsync(ExpressTransactionDto dto, Parties parties, DateTime createdAtUtc)
        {
            var date = BankClock.ToLocal(createdAtUtc);
            var sourceLast4 = dto.SourceAccountNumber[^4..];
            var targetLast4 = dto.DestinationAccountNumber[^4..];

            var senderOk = await TrySendAsync(parties.SourceUser, $"Transacción realizada a la cuenta {targetLast4}",
                "Se ha realizado una transacción desde su cuenta.", "Monto transferido", dto.Amount, date, "Cuenta destino terminada en", targetLast4);
            var recipientOk = await TrySendAsync(parties.TargetUser, $"Transacción enviada desde la cuenta {sourceLast4}",
                "Ha recibido una transacción en su cuenta.", "Monto recibido", dto.Amount, date, "Cuenta origen terminada en", sourceLast4);

            return senderOk && recipientOk;
        }

        private async Task<bool> TrySendAsync(User user, string subject, string intro, string amountLabel, decimal amount, DateTime date, string accountLabel, string accountLast4)
        {
            if (string.IsNullOrEmpty(user.Email)) return false;

            try
            {
                await emailService.SendNotificationEmailAsync(user.Email, subject, $@"
                    <p>Hola {user.FirstName},</p>
                    <p>{intro}</p>
                    <ul>
                        <li><strong>{amountLabel}:</strong> RD$ {amount:N2}</li>
                        <li><strong>{accountLabel}:</strong> {accountLast4}</li>
                        <li><strong>Fecha y hora:</strong> {date:dd/MM/yyyy HH:mm:ss}</li>
                    </ul>
                    <p>Si usted no reconoce esta operación, comuníquese con la entidad bancaria.</p>");
                return true;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "No se pudo enviar el correo de notificación de la transacción.");
                return false;
            }
        }
    }
}
