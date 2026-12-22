using ArtemisBankingPro.Application.Interfaces.Services;
using MediatR;

namespace ArtemisBankingPro.Application.Features.Users.Commands.ActivateUser
{
    public class ActivateUserCommandHandler(IIdentityService identityService) : IRequestHandler<ActivateUserCommand, bool>
    {
        public async Task<bool> Handle(ActivateUserCommand request, CancellationToken cancellationToken)
        {
            await identityService.ActivateAsync(request.Token);
            return true;
        }
    }
}
