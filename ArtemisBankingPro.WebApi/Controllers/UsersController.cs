using ArtemisBankingPro.Application.DTOs.Users;
using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Application.Features.Users.Commands.CreateUser;
using ArtemisBankingPro.Application.Features.Accounts.Queries;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Application.Features.Users.Commands.ToggleUserStatus;
using ArtemisBankingPro.Application.Features.Users.Commands.UpdateUser;
using ArtemisBankingPro.Application.Features.Users.Queries;
using ArtemisBankingPro.Application.Features.Users.Queries.GetAllUsers;
using ArtemisBankingPro.Application.Features.Users.Queries.GetCommerceUsers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Security.Claims;
using System.Threading.Tasks;

namespace ArtemisBankingPro.WebApi.Controllers
{
    /// <summary>
    /// Controlador para la gestión administrativa de usuarios en el sistema.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = nameof(Roles.Administrador))]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public class UsersController(IMediator mediator) : ControllerBase
    {
        /// <summary>
        /// Obtiene un listado de todos los usuarios registrados, filtrado opcionalmente por rol.
        /// </summary>
        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAll([FromQuery] string? roleFilter, [FromQuery] int page = 1)
        {
            var query = new GetAllUsersQuery
            {
                RoleFilter = roleFilter,
                Page = page,
                PageSize = 20
            };

            var result = await mediator.Send(query);
            return Ok(result);
        }

        /// <summary>
        /// Obtiene un listado paginado de los usuarios vinculados a comercios.
        /// </summary>
        [HttpGet("commerce")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetCommerceUsers([FromQuery] int page = 1)
        {
            var query = new GetCommerceUsersQuery
            {
                Page = page,
                PageSize = 20
            };

            var result = await mediator.Send(query);
            return Ok(result);
        }

        /// <summary>
        /// Crea un nuevo usuario en el sistema. No se permite crear rol Comercio por este endpoint.
        /// </summary>
        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserCommand command)
        {
            if (command.RoleId == (int)Roles.Comercio)
                throw new ArgumentException("Para crear un usuario comercio debe usar el endpoint /api/users/commerce/{commerceId}.");

            var userId = await mediator.Send(command);
            return await CreatedUserResponse(userId);
        }

        /// <summary>
        /// Crea un nuevo usuario asociado a un comercio específico.
        /// </summary>
        [HttpPost("commerce/{commerceId}")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CreateCommerceUser(int commerceId, [FromBody] CreateUserCommand command)
        {
            command.RoleId = (int)Roles.Comercio;
            command.CommerceId = commerceId;

            var userId = await mediator.Send(command);
            return await CreatedUserResponse(userId);
        }

        /// <summary>
        /// Actualiza la información general de un usuario existente (el rol no se modifica).
        /// </summary>
        [HttpPut("{id}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> UpdateUser(int id, [FromBody] UpdateUserCommand command)
        {
            if (id != command.Id)
                throw new ArgumentException("El ID en la ruta no coincide con el ID del cuerpo.");

            await mediator.Send(command);
            return NoContent();
        }

        /// <summary>
        /// Activa (status = true) o inactiva (status = false) un usuario.
        /// </summary>
        [HttpPatch("{id}/status")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateUserStatusDto request)
        {
            if (request?.Status is null)
                throw new ArgumentException("El campo status es requerido.");

            var currentUserIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (int.TryParse(currentUserIdClaim, out int currentUserId) && currentUserId == id)
                throw new ForbiddenAccessException("No puede cambiar su propio estado.");

            await mediator.Send(new ToggleUserStatusCommand { UserId = id, Status = request.Status });
            return NoContent();
        }

        /// <summary>
        /// Obtiene la información de un usuario por su identificador único.
        /// </summary>
        [HttpGet("{id}")]
        [ProducesResponseType(typeof(UserDetailResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetUserById(int id)
        {
            var user = await mediator.Send(new GetUserByIdQuery { Id = id })
                ?? throw new KeyNotFoundException("Usuario no encontrado.");

            var mainAccount = await mediator.Send(new GetPrincipalAccountByClientIdQuery { ClientId = user.Id });

            // Se devuelve un DTO para no exponer PasswordHash ni datos internos de la entidad.
            return Ok(new UserDetailResponseDto
            {
                Id = user.Id.ToString(),
                UserName = user.Username,
                Identification = user.Cedula,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email,
                Role = ((Roles)user.RoleId).ToString(),
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt,
                MainAccount = mainAccount is null ? null : new UserMainAccountDto
                {
                    AccountNumber = mainAccount.AccountNumber,
                    Balance = mainAccount.Balance,
                    IsPrincipal = mainAccount.IsPrincipal,
                    Status = mainAccount.Status.ToString()
                }
            });
        }

        private async Task<IActionResult> CreatedUserResponse(int userId)
        {
            var user = await mediator.Send(new GetUserByIdQuery { Id = userId });
            var body = new
            {
                id = userId.ToString(),
                userName = user?.Username,
                email = user?.Email,
                role = user is null ? null : ((Roles)user.RoleId).ToString(),
                isActive = user?.IsActive ?? false
            };
            return CreatedAtAction(nameof(GetUserById), new { id = userId }, body);
        }
    }
}
