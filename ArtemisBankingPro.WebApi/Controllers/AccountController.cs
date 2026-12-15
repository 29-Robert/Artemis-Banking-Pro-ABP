using ArtemisBankingPro.Application.DTOs;
using ArtemisBankingPro.Application.DTOs.Users;
using ArtemisBankingPro.Application.Features.Users.Commands.ActivateUser;
using ArtemisBankingPro.Application.Features.Users.Commands.ForgotPassword;
using ArtemisBankingPro.Application.Features.Users.Commands.ResetPassword;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ArtemisBankingPro.WebApi.Controllers
{
    /// <summary>
    /// Controlador para la autenticación y activación de cuentas de usuario.
    /// </summary>
    [Route("account")]
    [ApiController]
    [Produces("application/json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public class AccountController(
        IMediator mediator) : ControllerBase
    {
        /// <summary>
        /// Autentica un usuario (Administrador o Comercio) y genera un token JWT.
        /// </summary>
        [HttpPost("login")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> Login([FromBody] LoginRequestDto request) 
        {
            var result = await mediator.Send(new ArtemisBankingPro.Application.Features.Users.Commands.Login.LoginCommand { Username = request.Username, Password = request.Password });
            return Ok(new { Jwt = result.Token });
        }

        /// <summary>
        /// Activa una cuenta de usuario mediante un token enviado en el cuerpo de la petición.
        /// </summary>
        [HttpPost("confirm")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> ConfirmAccount([FromBody] ActivateUserCommand command)
        {
            if (string.IsNullOrEmpty(command.Token))
                throw new ArgumentException("El token es requerido en el cuerpo de la petición.");

            await mediator.Send(command);
            return NoContent();
        }

        /// <summary>
        /// Activa una cuenta de usuario mediante un token en el query string (para enlaces de correo).
        /// </summary>
        [HttpGet("activate")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> ActivateAccount([FromQuery] string token)
        {
            if (string.IsNullOrEmpty(token))
                throw new ArgumentException("El token es requerido.");

            var command = new ActivateUserCommand { Token = token };
            await mediator.Send(command);

            return Ok(new { Message = "Su cuenta ha sido activada exitosamente. Ya puede iniciar sesión." });
        }

        /// <summary>
        /// Solicita un token de restablecimiento de contraseña. Inactiva temporalmente al usuario.
        /// </summary>
        [HttpPost("get-reset-token")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetResetToken([FromBody] ForgotPasswordRequestDto request)
        {
            if (string.IsNullOrWhiteSpace(request.UserName))
                throw new ArgumentException("El nombre de usuario es requerido.");

            // Sin ResetUrlFormat: el correo de la API lleva el token en el cuerpo, no un enlace.
            await mediator.Send(new ForgotPasswordCommand { Username = request.UserName, FromApi = true });
            return NoContent();
        }

        /// <summary>
        /// Restablece la contraseña del usuario con un token válido y reactiva su cuenta.
        /// </summary>
        [HttpPost("reset-password")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequestDto request)
        {
            if (!int.TryParse(request.UserId, out var userId) || userId <= 0)
                throw new ArgumentException("El campo userId es requerido y debe ser un identificador válido.");

            // Token, contraseña y confirmación se validan en ResetPasswordCommandValidator (400 si fallan).
            await mediator.Send(new ResetPasswordCommand
            {
                UserId = userId,
                Token = request.Token,
                NewPassword = request.Password,
                ConfirmPassword = request.ConfirmPassword
            });
            return NoContent();
        }
    }
}
