using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using MediatR;

namespace ArtemisBankingPro.Application.Features.Users.Commands.ToggleUserStatus
{
    public class ToggleUserStatusCommand : IRequest<bool>
    {
        public int UserId { get; set; }

        /// <summary>
        /// Estado deseado (API: body "status"). Si es null, se invierte el estado actual (WebApp).
        /// </summary>
        public bool? Status { get; set; }
    }

    public class ToggleUserStatusCommandHandler(
        IGenericRepository<User> userRepository) : IRequestHandler<ToggleUserStatusCommand, bool>
    {
        public async Task<bool> Handle(ToggleUserStatusCommand request, CancellationToken cancellationToken)
        {
            var user = await userRepository.GetByIdAsync(request.UserId);
            if (user == null)
                throw new KeyNotFoundException("Usuario no encontrado.");

            user.IsActive = request.Status ?? !user.IsActive;
            await userRepository.UpdateAsync(user);
            await userRepository.SaveChangesAsync();

            return user.IsActive;
        }
    }
}