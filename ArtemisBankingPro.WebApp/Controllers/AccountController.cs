using ArtemisBankingPro.Application.Features.Users.Commands.ActivateUser;
using ArtemisBankingPro.Application.Features.Users.Commands.ForgotPassword;
using ArtemisBankingPro.Application.Features.Users.Commands.ResetPassword;
using ArtemisBankingPro.Application.Features.Users.Commands.RequestResendActivationEmail;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.WebApp.ViewModels;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ArtemisBankingPro.WebApp.Controllers
{
    public class AccountController(
        IIdentityService identityService,
        SignInManager<User> signInManager,
        IMediator mediator) : Controller
    {
        [HttpGet]
        public IActionResult Login()
        {
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                var role = User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Role)?.Value;
                if (role == "Administrador") return RedirectToAction("Index", "Admin");
                if (role == "Cajero") return RedirectToAction("Index", "Cashier");
                if (role == "Cliente") return RedirectToAction("Index", "Client");

                return RedirectToAction("Index", "Home");
            }
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var check = await identityService.CheckCredentialsAsync(model.Username, model.Password);
            if (check.Status != CredentialStatus.Valid)
            {
                ModelState.AddModelError(string.Empty, check.Status switch
                {
                    CredentialStatus.Inactive => "Su cuenta se encuentra inactiva. Debe activar su cuenta mediante el enlace enviado a su correo electrónico registrado. Si no lo recibió, utilice la opción de reenviar enlace.",
                    CredentialStatus.LockedOut => "Su cuenta está bloqueada temporalmente por varios intentos fallidos. Intente de nuevo en unos minutos.",
                    _ => "Los datos de acceso son inválidos."
                });
                return View(model);
            }

            var user = check.User!;
            if (user.RoleId == (int)Roles.Comercio)
            {
                ModelState.AddModelError(string.Empty, "Este usuario no tiene permisos para acceder a la aplicación web.");
                return View(model);
            }

            // Cookie de ASP.NET Identity con id, usuario, correo y rol.
            await signInManager.SignInAsync(user, isPersistent: false);

            return (Roles)user.RoleId switch
            {
                Roles.Administrador => RedirectToAction("Index", "Admin"),
                Roles.Cajero => RedirectToAction("Index", "Cashier"),
                Roles.Cliente => RedirectToAction("Index", "Client"),
                _ => RedirectToAction("Index", "Home")
            };
        }

        [HttpGet]
        public async Task<IActionResult> Activate(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                ViewBag.Error = "El enlace de activación no es válido.";
                return View();
            }

            try
            {
                var command = new ActivateUserCommand { Token = token };
                await mediator.Send(command);

                ViewBag.Message = "Su cuenta ha sido activada correctamente. Ya puede iniciar sesión.";
                return View();
            }
            catch (Exception ex)
            {
                ViewBag.Error = ex.Message;
                return View();
            }
        }

        [HttpGet]
        public IActionResult ResendActivation()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> ResendActivation(ResendActivationViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var command = new RequestResendActivationEmailCommand 
            { 
                EmailOrUsername = model.EmailOrUsername,
                ActivationUrlFormat = Url.Action("Activate", "Account", new { token = "TOKENPLACEHOLDER" }, Request.Scheme)
            };

            await mediator.Send(command);

            ViewBag.Message = "Si la cuenta existe y está pendiente de activación, se ha enviado un correo con el nuevo enlace.";
            return View();
        }

        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var command = new ForgotPasswordCommand 
            { 
                Username = model.Username,
                ResetUrlFormat = Url.Action("ResetPassword", "Account", new { token = "TOKENPLACEHOLDER" }, Request.Scheme)
            };

            try
            {
                await mediator.Send(command);
                ViewBag.Message = "Se ha enviado un enlace de restablecimiento de contraseña al correo electrónico registrado.";
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }

            return View();
        }

        [HttpGet]
        public IActionResult ResetPassword(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                ViewBag.Error = "El enlace de restablecimiento no es válido.";
                return View();
            }

            var model = new ResetPasswordViewModel { Token = token };
            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            try
            {
                var command = new ResetPasswordCommand
                {
                    Token = model.Token,
                    NewPassword = model.Password,
                    ConfirmPassword = model.ConfirmPassword
                };

                await mediator.Send(command);

                TempData["SuccessMessage"] = "Su contraseña ha sido restablecida correctamente. Ya puede iniciar sesión.";
                return RedirectToAction("Login");
            }
            catch (FluentValidation.ValidationException vex)
            {
                foreach (var error in vex.Errors)
                    ModelState.AddModelError(string.Empty, error.ErrorMessage);
                return View(model);
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Logout()
        {
            await signInManager.SignOutAsync();
            return RedirectToAction("Login", "Account");
        }

        [HttpGet]
        public IActionResult AccessDenied()
        {
            var role = User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Role)?.Value;
            ViewBag.Role = role;
            return View();
        }
    }
}
