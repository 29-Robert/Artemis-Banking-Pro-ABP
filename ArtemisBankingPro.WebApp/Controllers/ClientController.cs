using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Application.DTOs;
using ArtemisBankingPro.Application.DTOs.Transactions;
using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Application.Extensions;
using ArtemisBankingPro.Application.Features.Accounts.Commands;
using ArtemisBankingPro.Application.Features.Accounts.Queries;
using ArtemisBankingPro.Application.Features.CreditCard.Queries;
using ArtemisBankingPro.Application.Features.Loans.Queries;
using ArtemisBankingPro.Application.Features.Users.Queries;
using ArtemisBankingPro.WebApp.ViewModels;
using AutoMapper;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace ArtemisBankingPro.WebApp.Controllers
{
    [Authorize(Roles = nameof(Roles.Cliente))]
    public class ClientController(IMediator mediator, IMapper mapper) : Controller
    {
        private string GetCurrentUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier);
        private int CurrentClientId => int.Parse(GetCurrentUserId());

        public async Task<IActionResult> Index()
        {
            try
            {
                var data = await mediator.Send(new GetClientHomeDataQuery { ClientId = GetCurrentUserId() });
                return View(data);
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = ex.Message;
                return RedirectToAction("Login", "Account");
            }
        }

        public async Task<IActionResult> AccountDetails(string accountNumber, int page = 1)
        {
            var account = await mediator.Send(new GetAccountByAccountNumberQuery { AccountNumber = accountNumber });
            if (account == null || account.UserId != int.Parse(GetCurrentUserId())) return NotFound();

            int pageSize = 10;
            var history = await mediator.Send(new GetStatementQuery
            {
                AccountNumber = accountNumber,
                Page = page,
                PageSize = pageSize
            });

            var accountDto = mapper.Map<Application.DTOs.Account.SavingsAccountListItemDto>(account);
            ViewBag.Account = accountDto;
            ViewBag.CurrentPage = page;
            ViewBag.PageSize = pageSize;
            return View(history);
        }

        public async Task<IActionResult> LoanDetails(string loanNumber)
        {
            try
            {
                return View(await mediator.Send(new GetLoanByNumberQuery { LoanNumber = loanNumber, ClientId = CurrentClientId }));
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }

        public async Task<IActionResult> CardDetails(int id)
        {
            var card = await GetOwnCardAsync(id);
            if (card == null) return NotFound();
            return View(card);
        }

        [HttpGet]
        public async Task<IActionResult> TransferOwn()
        {
            var data = await mediator.Send(new GetClientHomeDataQuery { ClientId = GetCurrentUserId() });
            ViewBag.Accounts = data.Accounts;
            return View(new OwnAccountTransferViewModel());
        }

        [HttpPost]
        public async Task<IActionResult> TransferOwn(OwnAccountTransferViewModel model)
        {
            var preview = await PreviewOwnTransferAsync(model, registerRejection: true);
            return preview == null
                ? await TransferFormAsync("TransferOwn", model)
                : RedirectToAction("ConfirmTransferOwn", model);
        }

        [HttpGet]
        public async Task<IActionResult> ConfirmTransferOwn(OwnAccountTransferViewModel model)
        {
            var preview = await PreviewOwnTransferAsync(model, registerRejection: false);
            return preview == null ? await TransferFormAsync("TransferOwn", model) : View(model);
        }

        [HttpPost]
        public async Task<IActionResult> ExecuteTransferOwn(OwnAccountTransferViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var data = await mediator.Send(new GetClientHomeDataQuery { ClientId = GetCurrentUserId() });
                ViewBag.Accounts = data.Accounts;
                return View("TransferOwn", model);
            }

            try
            {
                var command = mapper.Map<TransferCommand>(model);
                command.ClientId = GetCurrentUserId();

                var result = await mediator.Send(command);
                if (result.Approved)
                {
                    TempData["SuccessMessage"] = "Transferencia entre cuentas propias realizada con éxito.";
                    return RedirectToAction("Index");
                }
                ModelState.AddModelError(string.Empty, result.RejectionReason ?? "No se pudo realizar la transferencia.");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }

            var homeData = await mediator.Send(new GetClientHomeDataQuery { ClientId = GetCurrentUserId() });
            ViewBag.Accounts = homeData.Accounts;
            return View("TransferOwn", model);
        }

        [HttpGet]
        public async Task<IActionResult> TransferExpress()
        {
            var data = await mediator.Send(new GetClientHomeDataQuery { ClientId = GetCurrentUserId() });
            ViewBag.Accounts = data.Accounts;
            return View(new ExpressTransactionViewModel());
        }

        [HttpPost]
        public async Task<IActionResult> TransferExpress(ExpressTransactionViewModel model)
        {
            var preview = await PreviewTransferAsync(model, isBeneficiary: false, registerRejection: true);
            return preview == null
                ? await TransferFormAsync("TransferExpress", model)
                : RedirectToAction("ConfirmTransferExpress", model);
        }

        [HttpGet]
        public Task<IActionResult> ConfirmTransferExpress(ExpressTransactionViewModel model) =>
            ConfirmTransferAsync(model, isBeneficiary: false, formView: "TransferExpress");

        [HttpPost]
        public Task<IActionResult> ExecuteTransferExpress(ExpressTransactionViewModel model) =>
            ExecuteTransferAsync(model, isBeneficiary: false, formView: "TransferExpress", "Transacción express realizada correctamente.");

        public async Task<IActionResult> Beneficiaries()
        {
            int clientId = int.Parse(GetCurrentUserId());
            var beneficiaries = await mediator.Send(new GetBeneficiariesByClientIdQuery { ClientId = clientId });
            return View(beneficiaries);
        }

        [HttpGet]
        public IActionResult AddBeneficiary()
        {
            return View(new CreateBeneficiaryViewModel());
        }

        [HttpPost]
        public async Task<IActionResult> AddBeneficiary(CreateBeneficiaryViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            try
            {
                var command = mapper.Map<CreateBeneficiaryCommand>(model);
                command.ClientId = int.Parse(GetCurrentUserId());
                await mediator.Send(command);
                TempData["SuccessMessage"] = "Beneficiario agregado correctamente.";
                return RedirectToAction("Beneficiaries");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(model);
            }
        }

        [HttpPost]
        public async Task<IActionResult> RemoveBeneficiary(int id)
        {
            try
            {
                await mediator.Send(new RemoveBeneficiaryCommand { Id = id, ClientId = int.Parse(GetCurrentUserId()) });
                TempData["SuccessMessage"] = "Beneficiario eliminado correctamente.";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            return RedirectToAction("Beneficiaries");
        }

        [HttpGet]
        public async Task<IActionResult> TransferBeneficiary(string destAccount)
        {
            var beneficiaries = await mediator.Send(new GetBeneficiariesByClientIdQuery { ClientId = CurrentClientId });
            var beneficiary = beneficiaries.FirstOrDefault(b => b.AccountNumber == destAccount);
            if (beneficiary == null) return NotFound();

            ViewBag.HolderName = $"{beneficiary.FirstName} {beneficiary.LastName}";
            return await TransferFormAsync("TransferBeneficiary", new ExpressTransactionViewModel { DestinationAccountNumber = destAccount });
        }

        [HttpPost]
        public async Task<IActionResult> TransferBeneficiary(ExpressTransactionViewModel model)
        {
            var preview = await PreviewTransferAsync(model, isBeneficiary: true, registerRejection: true);
            return preview == null
                ? await TransferFormAsync("TransferBeneficiary", model)
                : RedirectToAction("ConfirmTransferBeneficiary", model);
        }

        [HttpGet]
        public Task<IActionResult> ConfirmTransferBeneficiary(ExpressTransactionViewModel model) =>
            ConfirmTransferAsync(model, isBeneficiary: true, formView: "TransferBeneficiary");

        [HttpPost]
        public Task<IActionResult> ExecuteTransferBeneficiary(ExpressTransactionViewModel model) =>
            ExecuteTransferAsync(model, isBeneficiary: true, formView: "TransferBeneficiary", "Transferencia a beneficiario realizada correctamente.");

        [HttpGet]
        public async Task<IActionResult> PayCreditCard(int id)
        {
            var card = await GetOwnCardAsync(id);
            if (card == null) return NotFound();
            return await CardFormAsync("PayCreditCard", new ClientCardPaymentViewModel { CardId = id }, card);
        }

        [HttpPost]
        public async Task<IActionResult> PayCreditCard(ClientCardPaymentViewModel model)
        {
            var card = await GetOwnCardAsync(model.CardId);
            if (card == null) return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    var command = mapper.Map<PayCreditCardOwnAccountCommand>(model);
                    command.CardNumber = card.CardNumber;
                    command.UserId = GetCurrentUserId();
                    await mediator.Send(command);
                    TempData["SuccessMessage"] = "Pago de tarjeta realizado con éxito.";
                    return RedirectToAction("Index");
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
            }

            return await CardFormAsync("PayCreditCard", model, card);
        }

        [HttpGet]
        public async Task<IActionResult> PayLoan(string loanNumber)
        {
            var data = await mediator.Send(new GetClientHomeDataQuery { ClientId = GetCurrentUserId() });
            ViewBag.Accounts = data.Accounts;
            var model = new LoanPaymentViewModel { LoanNumber = loanNumber };
            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> PayLoan(LoanPaymentViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var data = await mediator.Send(new GetClientHomeDataQuery { ClientId = GetCurrentUserId() });
                ViewBag.Accounts = data.Accounts;
                return View(model);
            }

            try
            {
                var command = mapper.Map<PayLoanOwnAccountCommand>(model);
                command.UserId = GetCurrentUserId();
                await mediator.Send(command);
                TempData["SuccessMessage"] = "Pago de préstamo realizado con éxito.";
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }

            var homeData = await mediator.Send(new GetClientHomeDataQuery { ClientId = GetCurrentUserId() });
            ViewBag.Accounts = homeData.Accounts;
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> CashAdvance(int id)
        {
            var card = await GetOwnCardAsync(id);
            if (card == null) return NotFound();
            return await CardFormAsync("CashAdvance", new CashAdvanceViewModel { CardId = id }, card);
        }

        [HttpPost]
        public async Task<IActionResult> CashAdvance(CashAdvanceViewModel model)
        {
            var card = await GetOwnCardAsync(model.CardId);
            if (card == null) return NotFound();

            return ModelState.IsValid
                ? RedirectToAction("ConfirmCashAdvance", model)
                : await CardFormAsync("CashAdvance", model, card);
        }

        [HttpGet]
        public async Task<IActionResult> ConfirmCashAdvance(CashAdvanceViewModel model)
        {
            var card = await GetOwnCardAsync(model.CardId);
            if (card == null) return NotFound();

            ViewBag.MaskedCardNumber = card.CardNumber.MaskCardNumber();
            ViewBag.Commission = model.Amount * 0.0625m;
            ViewBag.TotalCharge = model.Amount + (model.Amount * 0.0625m);
            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> ExecuteCashAdvance(CashAdvanceViewModel model)
        {
            var card = await GetOwnCardAsync(model.CardId);
            if (card == null) return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    var command = mapper.Map<CashAdvanceCommand>(model);
                    command.CardNumber = card.CardNumber;
                    command.UserId = GetCurrentUserId();
                    await mediator.Send(command);
                    TempData["SuccessMessage"] = "Avance de efectivo procesado con éxito.";
                    return RedirectToAction("Index");
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
            }

            return await CardFormAsync("CashAdvance", model, card);
        }

        private Task<CreditCard> GetOwnCardAsync(int cardId) =>
            mediator.Send(new GetClientCreditCardQuery { CardId = cardId, ClientId = CurrentClientId });

        private async Task<IActionResult> CardFormAsync(string viewName, object model, CreditCard card)
        {
            await LoadAccountsAsync();
            ViewBag.MaskedCardNumber = card.CardNumber.MaskCardNumber();
            return View(viewName, model);
        }

        private async Task<IActionResult> TransferFormAsync(string viewName, object model)
        {
            await LoadAccountsAsync();
            return View(viewName, model);
        }

        private async Task LoadAccountsAsync()
        {
            var data = await mediator.Send(new GetClientHomeDataQuery { ClientId = GetCurrentUserId() });
            ViewBag.Accounts = data.Accounts;
        }

        private Task<TransferPreviewDto> PreviewOwnTransferAsync(OwnAccountTransferViewModel model, bool registerRejection) =>
            SendPreviewAsync(new PreviewTransferCommand
            {
                SourceAccountNumber = model.SourceAccountNumber,
                DestinationAccountNumber = model.DestinationAccountNumber,
                Amount = model.Amount,
                IsOwnAccount = true,
                RegisterRejection = registerRejection
            });

        private Task<TransferPreviewDto> PreviewTransferAsync(ExpressTransactionViewModel model, bool isBeneficiary, bool registerRejection) =>
            SendPreviewAsync(new PreviewTransferCommand
            {
                SourceAccountNumber = model.SourceAccountNumber,
                DestinationAccountNumber = model.DestinationAccountNumber,
                Amount = model.Amount,
                IsBeneficiary = isBeneficiary,
                RegisterRejection = registerRejection
            });

        // Valida antes de confirmar. Si algo falla, deja el motivo en ModelState y devuelve null.
        private async Task<TransferPreviewDto> SendPreviewAsync(PreviewTransferCommand command)
        {
            if (!ModelState.IsValid) return null;

            command.ClientId = CurrentClientId;
            try
            {
                return await mediator.Send(command);
            }
            catch (BusinessException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return null;
            }
        }

        private async Task<IActionResult> ConfirmTransferAsync(ExpressTransactionViewModel model, bool isBeneficiary, string formView)
        {
            var preview = await PreviewTransferAsync(model, isBeneficiary, registerRejection: false);
            if (preview == null) return await TransferFormAsync(formView, model);

            ViewBag.DestinationHolder = preview.DestinationHolderFullName;
            return View(model);
        }

        private async Task<IActionResult> ExecuteTransferAsync(ExpressTransactionViewModel model, bool isBeneficiary, string formView, string successMessage)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var command = mapper.Map<TransferCommand>(model);
                    command.IsBeneficiary = isBeneficiary;
                    command.ClientId = GetCurrentUserId();
                    var result = await mediator.Send(command);
                    TempData["SuccessMessage"] = result.WarningMessage ?? successMessage;
                    return RedirectToAction("Index");
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
            }

            return await TransferFormAsync(formView, model);
        }
    }
}
