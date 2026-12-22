using ArtemisBankingPro.Application.DTOs.Users;
using ArtemisBankingPro.Application.Interfaces.Services;
using MediatR;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ArtemisBankingPro.Application.Features.Users.Commands.Login
{
    public class LoginCommandHandler(
        IIdentityService identityService,
        IJwtService jwtService) : IRequestHandler<LoginCommand, LoginResponseDto>
    {
        public async Task<LoginResponseDto> Handle(LoginCommand request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(request.Username) || string.IsNullOrEmpty(request.Password))
            {
                throw new ArgumentException("Faltan parámetros requeridos.");
            }

            var check = await identityService.CheckCredentialsAsync(request.Username, request.Password);
            var user = check.Status switch
            {
                CredentialStatus.Valid => check.User!,
                CredentialStatus.Inactive => throw new UnauthorizedAccessException("Su cuenta se encuentra inactiva. Debe activar su cuenta antes de iniciar sesión."),
                CredentialStatus.LockedOut => throw new UnauthorizedAccessException("Su cuenta está bloqueada temporalmente por varios intentos fallidos. Intente de nuevo en unos minutos."),
                _ => throw new UnauthorizedAccessException("Credenciales inválidas.")
            };

            if (user.RoleId != (int)ArtemisBankingPro.Domain.Enums.Roles.Administrador && user.RoleId != (int)ArtemisBankingPro.Domain.Enums.Roles.Comercio)
            {
                throw new ArtemisBankingPro.Application.Exceptions.ForbiddenAccessException("Acceso denegado. No tiene permisos para utilizar este recurso.");
            }

            var token = jwtService.GenerateToken(user);

            return new LoginResponseDto
            {
                Token = token,
                UserId = user.Id.ToString(),
                UserName = user.Username,
                Email = user.Email,
                Role = user.Role?.Name ?? ((ArtemisBankingPro.Domain.Enums.Roles)user.RoleId).ToString(),
                CommerceId = user.CommerceId,
                Expiration = DateTime.UtcNow.AddHours(1)
            };
        }
    }
}
