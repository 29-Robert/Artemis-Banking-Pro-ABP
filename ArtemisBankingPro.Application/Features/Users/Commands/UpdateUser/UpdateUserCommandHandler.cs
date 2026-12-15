using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using MediatR;

namespace ArtemisBankingPro.Application.Features.Users.Commands.UpdateUser
{
    public class UpdateUserCommandHandler(
        IGenericRepository<User> userRepository,
        ISavingsAccountService savingsAccountService) : IRequestHandler<UpdateUserCommand>
    {
        public async Task Handle(UpdateUserCommand request, CancellationToken cancellationToken)
        {
            var user = await userRepository.GetByIdAsync(request.Id) ?? throw new KeyNotFoundException("El usuario no fue encontrado.");

            // Usuario, correo y cédula deben seguir siendo únicos frente a los demás usuarios.
            var others = (await userRepository.GetAllAsync()).Where(u => u.Id != user.Id);
            if (others.Any(u => u.Username == request.Username || u.Email == request.Email || u.Cedula == request.Cedula))
                throw new ConflictException("El usuario, correo o cédula ya pertenece a otro usuario.");

            user.FirstName = request.FirstName;
            user.LastName = request.LastName;
            user.Cedula = request.Cedula;
            user.Email = request.Email;
            user.Username = request.Username;

            if (!string.IsNullOrEmpty(request.Password))
            {
                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
            }

            await userRepository.SaveChangesAsync();

            if (request.AdditionalAmount > 0 && user.RoleId == (int)ArtemisBankingPro.Domain.Enums.Roles.Cliente)
            {
                await savingsAccountService.CreditToMainAsync(user.Id.ToString(), request.AdditionalAmount);
            }
        }
    }
}
