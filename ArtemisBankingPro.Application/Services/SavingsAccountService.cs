using ArtemisBankingPro.Application.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Application.DTOs.Account;
using ArtemisBankingPro.Application.DTOs.Home;
using ArtemisBankingPro.Application.DTOs.CreditCard;
using ArtemisBankingPro.Application.DTOs.Loan;
using ArtemisBankingPro.Application.Interfaces.Repositories;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ArtemisBankingPro.Application.Services
{
    public class SavingsAccountService : ISavingsAccountService
    {
        private readonly ILogger<SavingsAccountService> _logger;
        private readonly ISavingsAccountRepository _accountRepository;
        private readonly ITransactionRepository _transactionRepository;
        private readonly IUserRepository _userRepository;
        private readonly ILoanRepository _loanRepository;
        private readonly ICreditCardRepository _creditCardRepository;
        private readonly IEmailService _emailService;

        public SavingsAccountService(
            ISavingsAccountRepository accountRepository,
            ITransactionRepository transactionRepository,
            IUserRepository userRepository,
            ILoanRepository loanRepository,
            ICreditCardRepository creditCardRepository,
            IEmailService emailService,
            ILogger<SavingsAccountService>? logger = null)
        {
            _accountRepository = accountRepository;
            _transactionRepository = transactionRepository;
            _userRepository = userRepository;
            _loanRepository = loanRepository;
            _creditCardRepository = creditCardRepository;
            _emailService = emailService;
            _logger = logger ?? NullLogger<SavingsAccountService>.Instance;
        }

        public async Task<SavingsAccountDetailDto> CreateSecondaryAccountAsync(CreateSecondaryAccountDto dto)
        {
            if (dto.InitialBalance < 0)
                throw new BusinessException("El balance inicial no puede ser negativo.");

            var user = await _userRepository.GetByCedulaAsync(dto.ClientCedula);

            if (user == null)
                throw new BusinessException("No existe un cliente registrado con esta cédula.");

            if (!user.IsActive)
                throw new BusinessException("No se puede asignar una cuenta a un cliente inactivo.");

            int userId = user.Id;

            var principalAccount = await _accountRepository.GetPrincipalByClientAsync(userId);

            if (principalAccount == null || principalAccount.Status != AccountStatus.Activa)
                throw new BusinessException("El cliente debe tener una cuenta de ahorro principal activa antes de asignarle una cuenta secundaria.");

            string newAccountNumber;
            bool isUnique = false;
            var random = new Random();

            do
            {
                newAccountNumber = random.Next(100000000, 999999999).ToString();
                var existingAccount = await _accountRepository.GetByAccountNumberAsync(newAccountNumber);
                var existingLoan = await _loanRepository.GetByLoanNumberAsync(newAccountNumber);
                if (existingAccount == null && existingLoan == null)
                {
                    isUnique = true;
                }
            } while (!isUnique);

            var newAccount = new SavingsAccount
            {
                UserId = userId,
                AccountNumber = newAccountNumber,
                Balance = dto.InitialBalance,
                Type = AccountType.Secundaria,
                IsPrincipal = false,
                Status = AccountStatus.Activa,
                CreatedAt = DateTime.UtcNow
            };

            await _accountRepository.AddAsync(newAccount);

            if (dto.InitialBalance > 0)
            {
                var initialTransaction = new Transaction
                {
                    AccountNumber = newAccount.AccountNumber,
                    Type = TransactionType.Credito,
                    Amount = dto.InitialBalance,
                    Status = TransactionStatus.Aprobada,
                    Description = "Asignación de balance inicial en cuenta secundaria",
                    CreatedAt = DateTime.UtcNow
                };

                await _transactionRepository.AddAsync(initialTransaction);
            }

            await _accountRepository.SaveChangesAsync();
            _logger.LogInformation("Cuenta secundaria CREADA: {Account}, Cliente ID: {ClientId}, Balance inicial: RD$ {Balance:N2}", newAccount.AccountNumber, newAccount.UserId, newAccount.Balance);

            return new SavingsAccountDetailDto
            {
                AccountNumber = newAccount.AccountNumber,
                Balance = newAccount.Balance,
                Status = newAccount.Status
            };
        }

        public async Task CancelSecondaryAccountAsync(string accountNumber)
        {
            var accountToCancel = await _accountRepository.GetByAccountNumberAsync(accountNumber);

            if (accountToCancel == null)
            {
                throw new BusinessException("La cuenta seleccionada no existe.");
            }

            if (accountToCancel.Status == AccountStatus.Cancelada)
            {
                throw new BusinessException("La cuenta seleccionada ya se encuentra cancelada.");
            }

            if (accountToCancel.IsPrincipal || accountToCancel.Type == AccountType.Principal)
            {
                throw new BusinessException("Las cuentas principales no pueden ser canceladas.");
            }

            var principalAccount = await _accountRepository.GetPrincipalByClientAsync(accountToCancel.UserId);

            if (principalAccount == null || principalAccount.Status != AccountStatus.Activa)
            {
                throw new BusinessException("No es posible cancelar la cuenta porque el cliente no tiene una cuenta principal activa para recibir los fondos.");
            }

            if (principalAccount.IsBlocked)
            {
                throw new BusinessException("No es posible cancelar la cuenta porque la cuenta principal del cliente se encuentra bloqueada.");
            }

            var user = await _userRepository.GetByIdAsync(accountToCancel.UserId);
            if (user == null || !user.IsActive)
            {
                throw new BusinessException("El usuario de la cuenta no se encuentra activo.");
            }

            if (accountToCancel.Balance > 0 )
            {
                decimal transferAmount = accountToCancel.Balance;
                
                var debitTransaction = new Transaction
                {
                    AccountNumber = accountToCancel.AccountNumber,
                    Type = TransactionType.Debito,
                    Amount = transferAmount,
                    Status = TransactionStatus.Aprobada,
                    Description = $"Transferencia automática por cancelación hacia cuenta principal {principalAccount.AccountNumber}",
                    RelatedEntity = principalAccount.AccountNumber,
                    CreatedAt = DateTime.UtcNow
                };
                await _transactionRepository.AddAsync(debitTransaction);

                var creditTransaction = new Transaction
                {
                    AccountNumber = principalAccount.AccountNumber,
                    Type = TransactionType.Credito,
                    Amount = transferAmount,
                    Status = TransactionStatus.Aprobada,
                    Description = $"Transferencia recibida por cancelación de cuenta secundaria {accountToCancel.AccountNumber}",
                    RelatedEntity = accountToCancel.AccountNumber,
                    CreatedAt = DateTime.UtcNow
                };
                await _transactionRepository.AddAsync(creditTransaction);

                principalAccount.Balance += transferAmount;
                accountToCancel.Balance = 0;

                await _accountRepository.UpdateAsync(principalAccount);
            }

            accountToCancel.Status = AccountStatus.Cancelada;

            await _accountRepository.UpdateAsync(accountToCancel);
            await _accountRepository.SaveChangesAsync();
            _logger.LogInformation("Cuenta secundaria CANCELADA: {Account}", accountNumber);
        }

        public async Task<IEnumerable<TransactionDto>> GetTransactionHistoryAsync(string accountNumber, int page, int pageSize)
        {
            var transactions = await _transactionRepository.GetPagedByAccountAsync(accountNumber, page, pageSize);

            var history = transactions.Select(t => new TransactionDto
            {
                Date = t.CreatedAt,
                Amount = t.Amount,

                Type = t.Type,
                Status = t.Status,

                Beneficiary = t.Type == TransactionType.Debito ? t.RelatedEntity : accountNumber,
                Origin = t.Type == TransactionType.Credito ? t.RelatedEntity : accountNumber,

                Description = t.Description
            }).ToList();

            return history;
        }

        public async Task<ClientHomeDto> GetClientHomeDataAsync(string clientId)
        {
            int idCliente = int.Parse(clientId);
            var user = await _userRepository.GetByIdAsync(idCliente);
            if (user == null) throw new BusinessException("Cliente no encontrado.");

            var allAccounts = await _accountRepository.GetAllAsync();
            var clientAccounts = allAccounts
                .Where(a => a.UserId == idCliente && a.Status == AccountStatus.Activa)
                .OrderByDescending(a => a.Type == AccountType.Principal)
                .ThenByDescending(a => a.Balance)
                .Select(a => new SavingsAccountListItemDto
                {
                    AccountNumber = a.AccountNumber,
                    ClientFullName = $"{user.FirstName} {user.LastName}",
                    Balance = a.Balance,
                    Type = a.Type,
                    Status = a.Status
                }).ToList();

            var loans = await _loanRepository.GetLoansByClientAsync(user.Id);
            var activeLoans = loans.Where(l => l.Status == "Activo" || l.Status == "Aprobado").ToList();
            var loanDtos = activeLoans.Select(l => new LoanResponseDto
            {
                Id = l.Id,
                LoanNumber = l.LoanNumber,
                ClientId = l.ClientId.ToString(),
                ClientFullName = $"{user.FirstName} {user.LastName}",
                CapitalAmount = l.CapitalAmount,
                TermInMonths = l.TermInMonths,
                AnnualInterestRate = l.AnnualInterestRate,
                Status = l.Status,
                PaidInstallments = l.Installments.Count(i => i.PaymentStatus == "Pagada"),
                TotalAmountToPay = l.Installments.Sum(i => i.PendingInstallmentAmount),
                ClientPaymentStatus = l.Installments.Any(i => i.PaymentStatus != "Pagada" && (i.IsLate || i.DueDate < DateTime.UtcNow)) ? "En mora" : "Al día"
            }).ToList();

            var cards = await _creditCardRepository.GetCardsByClientAsync(user.Id);
            var activeCards = cards.Where(c => c.Status == "Activa").Select(c => new CreditCardResponseDto
            {
                Id = c.Id,
                MaskedCardNumber = c.CardNumber.MaskCardNumber(),
                LastFourDigits = c.CardNumber.Length >= 4 ? c.CardNumber.Substring(c.CardNumber.Length - 4) : c.CardNumber,
                CreditLimit = c.CreditLimit,
                CurrentDebt = c.CurrentDebt,
                AvailableCredit = c.CreditLimit - c.CurrentDebt,
                ExpirationDate = $"{c.ExpirationMonth}/{c.ExpirationYear[^2..]}",
                Status = c.Status
            }).ToList();

            return new ClientHomeDto
            {
                Accounts = clientAccounts,
                Loans = loanDtos,
                CreditCards = activeCards
            };
        }

        public async Task CreditToMainAccountAsync(string clientId, decimal amount)
        {
            int cId = int.Parse(clientId);
            var mainAccount = await _accountRepository.GetPrincipalByClientAsync(cId);
            if (mainAccount == null)
            {
                throw new BusinessException("El cliente no tiene una cuenta principal activa.");
            }
            mainAccount.Balance += amount;
            await _accountRepository.UpdateAsync(mainAccount);

            var transaction = new Transaction
            {
                AccountNumber = mainAccount.AccountNumber,
                Type = TransactionType.Credito,
                Amount = amount,
                Status = TransactionStatus.Aprobada,
                Description = "Acreditación de préstamo aprobado",
                PerformedByUserId = cId,
                CreatedAt = DateTime.UtcNow
            };
            await _transactionRepository.AddAsync(transaction);
            await _accountRepository.SaveChangesAsync();
        }

        public async Task ProcessCreditCardPaymentOwnAccountAsync(string sourceAccountNumber, string cardNumber, decimal amount, string clientId)
        {
            if (amount <= 0) throw new BusinessException("El monto a pagar debe ser mayor que cero.");
            var ownerId = int.Parse(clientId);

            var account = await _accountRepository.GetByAccountNumberAsync(sourceAccountNumber);
            if (account == null || account.UserId != ownerId)
                throw new BusinessException("La cuenta de ahorro de origen no existe o no le pertenece.");

            if (account.Status == AccountStatus.Cancelada)
                throw new BusinessException("La cuenta seleccionada está cancelada.");

            if (account.IsBlocked)
                throw new BusinessException("La cuenta de ahorros seleccionada se encuentra bloqueada.");

            var user = await _userRepository.GetByIdAsync(account.UserId);
            if (user == null || !user.IsActive)
                throw new BusinessException("El usuario de la cuenta no se encuentra activo.");

            var card = await _creditCardRepository.GetByCardNumberAsync(cardNumber);
            if (card == null || card.ClientId != ownerId)
                throw new BusinessException("La tarjeta de crédito no existe o no le pertenece.");

            if (card.Status != "Activa")
                throw new BusinessException("La tarjeta de crédito seleccionada no está activa.");

            if (card.CurrentDebt <= 0)
                throw new BusinessException("La tarjeta seleccionada no tiene deuda pendiente.");

            // Si el monto supera la deuda, solo se cobra la deuda: el excedente no se descuenta.
            var appliedAmount = Math.Min(amount, card.CurrentDebt);

            if (account.Balance - account.BlockedAmount < appliedAmount)
            {
                await RegisterRejectedPaymentAsync(sourceAccountNumber, appliedAmount, $"Pago de tarjeta de crédito propia {cardNumber[^4..]}: fondos insuficientes", cardNumber[^4..]);
                throw new BusinessException("No dispone del monto requerido en la cuenta seleccionada.");
            }

            amount = appliedAmount;
            card.CurrentDebt -= amount;
            account.Balance -= amount;

            await _creditCardRepository.UpdateAsync(card);
            await _accountRepository.UpdateAsync(account);

            var transaction = new Transaction
            {
                AccountNumber = sourceAccountNumber,
                Type = TransactionType.Debito,
                Amount = amount,
                Status = TransactionStatus.Aprobada,
                Description = $"Pago de tarjeta de crédito propia {card.CardNumber[^4..]}",
                RelatedEntity = card.CardNumber[^4..],
                CreatedAt = DateTime.UtcNow
            };
            await _transactionRepository.AddAsync(transaction);
            await _accountRepository.SaveChangesAsync();
            _logger.LogInformation("Pago de tarjeta propia REALIZADO. Cliente: {ClientId}, Cuenta: {Account}, Tarjeta: {Card}, Monto: RD$ {Amount:N2}", clientId, sourceAccountNumber, cardNumber.MaskCardNumber(), amount);

            // Notificación por correo
            try
            {
                string body = $"Hola,\nSe ha realizado el pago de tu tarjeta de crédito desde tu cuenta propia.\n" +
                              $"Cuenta de ahorro: {sourceAccountNumber}\n" +
                              $"Tarjeta de crédito: {cardNumber.MaskCardNumber()}\n" +
                              $"Monto pagado: RD$ {amount:N2}\n" +
                              $"Fecha: {DateTime.Now:dd/MM/yyyy HH:mm:ss}\n";
                await _emailService.SendNotificationEmailAsync(user.Email ?? "soporte@artemisbanking.com", $"Pago realizado a la tarjeta {card.CardNumber[^4..]}", body);
            }
            catch (Exception emailEx)
            {
                _logger.LogWarning(emailEx, "No se pudo enviar el correo de notificación de pago de tarjeta.");
            }
        }

        public async Task ProcessLoanPaymentOwnAccountAsync(string sourceAccountNumber, string loanNumber, decimal amount, string clientId)
        {
            if (amount <= 0) throw new BusinessException("El monto a pagar debe ser mayor que cero.");
            var ownerId = int.Parse(clientId);

            var account = await _accountRepository.GetByAccountNumberAsync(sourceAccountNumber);
            if (account == null || account.UserId != ownerId)
                throw new BusinessException("La cuenta de ahorro de origen no existe o no le pertenece.");

            if (account.Status == AccountStatus.Cancelada)
                throw new BusinessException("La cuenta seleccionada está cancelada.");

            if (account.IsBlocked)
                throw new BusinessException("La cuenta de ahorros seleccionada se encuentra bloqueada.");

            var user = await _userRepository.GetByIdAsync(account.UserId);
            if (user == null || !user.IsActive)
                throw new BusinessException("El usuario de la cuenta no se encuentra activo.");

            var loan = await _loanRepository.GetByLoanNumberAsync(loanNumber);
            if (loan == null || loan.ClientId != ownerId)
                throw new BusinessException("El préstamo no existe o no le pertenece.");

            if (loan.Status != "Activo" && loan.Status != "Aprobado")
                throw new BusinessException("El préstamo seleccionado no está activo.");

            // Cuotas no saldadas (pendientes o parcialmente pagadas), de la más antigua a la más reciente.
            var pendingInstallments = loan.Installments
                .Where(i => i.PaymentStatus != "Pagada" && i.PendingInstallmentAmount > 0)
                .OrderBy(i => i.InstallmentNumber)
                .ToList();

            var remainingDebt = pendingInstallments.Sum(i => i.PendingInstallmentAmount);
            if (remainingDebt <= 0)
                throw new BusinessException("El préstamo seleccionado no tiene cuotas pendientes de pago.");

            // Si el monto supera la deuda, solo se cobra la deuda: el excedente no se descuenta.
            var appliedAmount = Math.Min(amount, remainingDebt);

            if (account.Balance - account.BlockedAmount < appliedAmount)
            {
                await RegisterRejectedPaymentAsync(sourceAccountNumber, appliedAmount, $"Pago de préstamo propio {loanNumber}: fondos insuficientes", loanNumber);
                throw new BusinessException("No dispone del monto requerido en la cuenta seleccionada.");
            }

            amount = appliedAmount;
            decimal remainingPayment = appliedAmount;

            foreach (var installment in pendingInstallments)
            {
                if (remainingPayment <= 0) break;

                if (remainingPayment >= installment.PendingInstallmentAmount)
                {
                    remainingPayment -= installment.PendingInstallmentAmount;
                    installment.PendingInstallmentAmount = 0;
                    installment.PaymentStatus = "Pagada";
                    installment.IsLate = false;
                }
                else
                {
                    installment.PendingInstallmentAmount -= remainingPayment;
                    installment.PaymentStatus = "Parcial";
                    remainingPayment = 0;
                }
            }

            if (loan.Installments.All(i => i.PendingInstallmentAmount == 0))
            {
                loan.Status = "Completado";
            }

            await _loanRepository.UpdateAsync(loan);

            account.Balance -= amount;
            await _accountRepository.UpdateAsync(account);

            var transaction = new Transaction
            {
                AccountNumber = sourceAccountNumber,
                Type = TransactionType.Debito,
                Amount = amount,
                Status = TransactionStatus.Aprobada,
                Description = $"Pago de préstamo propio {loanNumber}",
                RelatedEntity = loanNumber,
                CreatedAt = DateTime.UtcNow
            };
            await _transactionRepository.AddAsync(transaction);
            await _accountRepository.SaveChangesAsync();
            _logger.LogInformation("Pago de préstamo propio REALIZADO. Cliente: {ClientId}, Cuenta: {Account}, Préstamo: {Loan}, Monto: RD$ {Amount:N2}", clientId, sourceAccountNumber, loanNumber, amount);

            // Notificación por correo
            try
            {
                string body = $"Hola,\nSe ha realizado el pago de tu préstamo desde tu cuenta propia.\n" +
                              $"Cuenta de ahorro: {sourceAccountNumber}\n" +
                              $"Préstamo: {loanNumber}\n" +
                              $"Monto pagado: RD$ {amount:N2}\n" +
                              $"Fecha: {DateTime.Now:dd/MM/yyyy HH:mm:ss}\n";
                await _emailService.SendNotificationEmailAsync(user.Email ?? "soporte@artemisbanking.com", $"Pago realizado al préstamo {loanNumber}", body);
            }
            catch (Exception emailEx)
            {
                _logger.LogWarning(emailEx, "No se pudo enviar el correo de notificación de pago de préstamo.");
            }
        }

        // Registra el intento rechazado sin afectar balances (lo exige el enunciado para fondos insuficientes).
        private async Task RegisterRejectedPaymentAsync(string accountNumber, decimal amount, string reason, string destination)
        {
            await _transactionRepository.AddAsync(new Transaction
            {
                AccountNumber = accountNumber,
                Type = TransactionType.Debito,
                Amount = amount,
                Status = TransactionStatus.Rechazada,
                Description = reason,
                RelatedEntity = destination,
                CreatedAt = DateTime.UtcNow
            });
            await _transactionRepository.SaveChangesAsync();
            _logger.LogWarning("Pago RECHAZADO. Cuenta: {Account}, Monto: RD$ {Amount:N2}, Razón: {Reason}", accountNumber, amount, reason);
        }

        public async Task ProcessCashAdvanceAsync(string sourceAccountNumber, string cardNumber, decimal amount, string clientId)
        {
            if (amount <= 0) throw new BusinessException("El monto del avance debe ser mayor que cero.");

            var account = await _accountRepository.GetByAccountNumberAsync(sourceAccountNumber);
            if (account == null || account.UserId != int.Parse(clientId))
                throw new BusinessException("La cuenta de ahorro de destino no existe o no le pertenece.");

            if (account.Status == AccountStatus.Cancelada)
                throw new BusinessException("La cuenta de ahorro seleccionada no se encuentra activa.");

            if (account.IsBlocked)
                throw new BusinessException("La cuenta de ahorros seleccionada se encuentra bloqueada.");

            var user = await _userRepository.GetByIdAsync(account.UserId);
            if (user == null || !user.IsActive)
                throw new BusinessException("El usuario de la cuenta no se encuentra activo.");

            var card = await _creditCardRepository.GetByCardNumberAsync(cardNumber);
            if (card == null || card.ClientId != account.UserId)
                throw new BusinessException("La tarjeta de crédito no existe o no le pertenece.");

            if (card.Status != "Activa")
                throw new BusinessException("La tarjeta seleccionada no se encuentra activa.");

            if (card.IsExpired())
                throw new BusinessException("La tarjeta seleccionada se encuentra vencida.");

            decimal interest = amount * 0.0625m;
            decimal totalCharge = amount + interest;

            decimal availableCredit = card.CreditLimit - card.CurrentDebt;
            var approved = availableCredit >= totalCharge;

            // El avance queda en el historial de consumos de la tarjeta, también si se rechaza.
            card.Consumptions.Add(new CreditCardConsumption
            {
                TransactionDate = DateTime.UtcNow,
                Amount = totalCharge,
                CommerceName = "AVANCE",
                Description = "Avance de efectivo",
                Status = approved ? "APROBADA" : "RECHAZADA",
                CreatedAt = DateTime.UtcNow
            });

            if (!approved)
            {
                await _creditCardRepository.UpdateAsync(card);
                await _creditCardRepository.SaveChangesAsync();
                _logger.LogWarning("Avance de efectivo RECHAZADO por crédito insuficiente. Cliente: {ClientId}, Tarjeta: {Card}, Cargo total: RD$ {Total:N2}", clientId, cardNumber.MaskCardNumber(), totalCharge);
                throw new BusinessException("El avance solicitado excede el crédito disponible de la tarjeta seleccionada.");
            }

            card.CurrentDebt += totalCharge;
            account.Balance += amount;

            await _creditCardRepository.UpdateAsync(card);
            await _accountRepository.UpdateAsync(account);

            var transaction = new Transaction
            {
                AccountNumber = sourceAccountNumber,
                Type = TransactionType.Credito,
                Amount = amount,
                Status = TransactionStatus.Aprobada,
                Description = $"Avance de efectivo desde tarjeta {cardNumber[^4..]}",
                RelatedEntity = cardNumber[^4..],
                CreatedAt = DateTime.UtcNow
            };
            await _transactionRepository.AddAsync(transaction);
            await _accountRepository.SaveChangesAsync();
            _logger.LogInformation("Avance de efectivo REALIZADO. Cliente: {ClientId}, Cuenta: {Account}, Tarjeta: {Card}, Monto: RD$ {Amount:N2}, Cargo total: RD$ {Total:N2}", clientId, sourceAccountNumber, cardNumber.MaskCardNumber(), amount, totalCharge);

            // Notificación por correo
            try
            {
                string body = $"Hola,\nSe ha procesado un avance de efectivo en tu tarjeta de crédito.\n" +
                              $"Tarjeta afectada: {cardNumber.MaskCardNumber()}\n" +
                              $"Monto depositado en cuenta de ahorros {sourceAccountNumber}: RD$ {amount:N2}\n" +
                              $"Comisión de avance cobrada (6.25%): RD$ {interest:N2}\n" +
                              $"Total cargado a la tarjeta: RD$ {totalCharge:N2}\n" +
                              $"Fecha: {DateTime.Now:dd/MM/yyyy HH:mm:ss}\n";
                await _emailService.SendNotificationEmailAsync(user.Email ?? "soporte@artemisbanking.com", $"Avance de efectivo desde la tarjeta {cardNumber[^4..]}", body);
            }
            catch (Exception emailEx)
            {
                _logger.LogWarning(emailEx, "No se pudo enviar el correo de notificación de avance de efectivo.");
            }
        }

        public async Task BlockAccountAsync(string accountNumber)
        {
            var account = await _accountRepository.GetByAccountNumberAsync(accountNumber);
            if (account == null) throw new BusinessException("La cuenta no existe.");
            account.IsBlocked = true;
            await _accountRepository.UpdateAsync(account);
            await _accountRepository.SaveChangesAsync();
            _logger.LogInformation("Cuenta BLOQUEADA: {Account}", accountNumber);
        }

        public async Task UnblockAccountAsync(string accountNumber)
        {
            var account = await _accountRepository.GetByAccountNumberAsync(accountNumber);
            if (account == null) throw new BusinessException("La cuenta no existe.");
            account.IsBlocked = false;
            await _accountRepository.UpdateAsync(account);
            await _accountRepository.SaveChangesAsync();
            _logger.LogInformation("Cuenta DESBLOQUEADA: {Account}", accountNumber);
        }

        public async Task SetBlockedAmountAsync(string accountNumber, decimal amount)
        {
            if (amount < 0) throw new BusinessException("El monto a retener no puede ser negativo.");
            var account = await _accountRepository.GetByAccountNumberAsync(accountNumber);
            if (account == null) throw new BusinessException("La cuenta no existe.");
            account.BlockedAmount = amount;
            await _accountRepository.UpdateAsync(account);
            await _accountRepository.SaveChangesAsync();
            _logger.LogInformation("Monto retenido ACTUALIZADO. Cuenta: {Account}, Monto: RD$ {Amount:N2}", accountNumber, amount);
        }

        public async Task CreditToMainAsync(string clientId, decimal amount)
        {
            if (amount < 0)
                throw new BusinessException("El monto a acreditar debe ser mayor que cero.");
            

            int userId = int.Parse(clientId);
            var principalAccount = await _accountRepository.GetPrincipalByClientAsync(userId);

            if (principalAccount == null || principalAccount.Status != AccountStatus.Activa)
                throw new BusinessException("El cliente no tiene una cuenta principal activa.");

            principalAccount.Balance += amount;
            await _accountRepository.UpdateAsync(principalAccount);

            var transaction = new Transaction
            {
                AccountNumber = principalAccount.AccountNumber,
                Type = TransactionType.Credito,
                Amount = amount,
                Status = TransactionStatus.Aprobada,
                Description = "Desembolso de fondos de préstamo aprobado",
                CreatedAt = DateTime.UtcNow
            };

            await _transactionRepository.AddAsync(transaction);
            await _accountRepository.SaveChangesAsync();
        }
    }
}