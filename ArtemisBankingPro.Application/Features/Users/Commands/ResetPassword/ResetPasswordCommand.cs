using ArtemisBankingPro.Application.Interfaces.Services;
using MediatR;

namespace ArtemisBankingPro.Application.Features.Users.Commands.ResetPassword
{
    public class ResetPasswordCommand : IRequest<bool>
    {
        public int? UserId { get; set; }
        public string Token { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public class ResetPasswordCommandHandler(IIdentityService identityService) : IRequestHandler<ResetPasswordCommand, bool>
    {
        public async Task<bool> Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
        {
            await identityService.ResetPasswordAsync(request.Token, request.NewPassword, request.UserId);
            return true;
        }
    }
}
