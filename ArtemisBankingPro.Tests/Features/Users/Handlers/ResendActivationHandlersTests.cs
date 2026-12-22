using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Application.Features.Users.Commands.RequestResendActivationEmail;
using ArtemisBankingPro.Application.Features.Users.Commands.ResendActivationEmail;
using ArtemisBankingPro.Application.Interfaces.Repositories;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ArtemisBankingPro.Tests.Features.Users.Handlers
{
    public class ResendActivationHandlersTests
    {
        private const string Token = "token-de-activacion";
        private readonly Mock<IIdentityService> _identity = new();
        private readonly Mock<IEmailService> _email = new();

        public ResendActivationHandlersTests()
        {
            _identity.Setup(i => i.GenerateActivationTokenAsync(It.IsAny<User>())).ReturnsAsync(Token);
        }

        // ---------- ResendActivationEmailCommand (lo usa el administrador)

        private ResendActivationEmailCommandHandler AdminHandler(User? user)
        {
            var users = new Mock<IGenericRepository<User>>();
            users.Setup(r => r.GetByIdAsync(It.IsAny<int>())).ReturnsAsync(user!);
            return new ResendActivationEmailCommandHandler(users.Object, _identity.Object, _email.Object);
        }

        [Fact]
        public async Task Resend_UserNotFound_Throws()
        {
            await Assert.ThrowsAsync<BusinessException>(() =>
                AdminHandler(null).Handle(new ResendActivationEmailCommand { UserId = 9 }, CancellationToken.None));
        }

        [Fact]
        public async Task Resend_ActiveUser_Throws_AndCreatesNoToken()
        {
            var handler = AdminHandler(new User { Id = 1, IsActive = true, Email = "a@test.com" });

            await Assert.ThrowsAsync<BusinessException>(() => handler.Handle(new ResendActivationEmailCommand { UserId = 1 }, CancellationToken.None));
            _identity.Verify(i => i.GenerateActivationTokenAsync(It.IsAny<User>()), Times.Never);
        }

        [Fact]
        public async Task Resend_InactiveUser_CreatesActivationToken_AndSendsLink()
        {
            var handler = AdminHandler(new User { Id = 1, IsActive = false, Email = "a@test.com" });

            var ok = await handler.Handle(new ResendActivationEmailCommand
            {
                UserId = 1,
                ActivationUrlFormat = "https://app/Account/Activate?token=TOKENPLACEHOLDER"
            }, CancellationToken.None);

            Assert.True(ok);
            _email.Verify(e => e.SendActivationEmailAsync("a@test.com", Token,
                $"https://app/Account/Activate?token={Token}"), Times.Once);
        }

        [Fact]
        public async Task Resend_EmailFailure_StillReturnsTrue()
        {
            _email.Setup(e => e.SendActivationEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .ThrowsAsync(new Exception("SMTP caído"));
            var handler = AdminHandler(new User { Id = 1, IsActive = false, Email = "a@test.com" });

            Assert.True(await handler.Handle(new ResendActivationEmailCommand { UserId = 1 }, CancellationToken.None));
            _identity.Verify(i => i.GenerateActivationTokenAsync(It.IsAny<User>()), Times.Once);
        }

        // ---------- RequestResendActivationEmailCommand (lo pide el propio usuario, sin login)

        private RequestResendActivationEmailCommandHandler PublicHandler(params User[] users)
        {
            var repo = new Mock<IUserRepository>();
            repo.Setup(r => r.GetByUsernameAsync(It.IsAny<string>()))
                .ReturnsAsync((string u) => Array.Find(users, x => x.Username == u)!);
            repo.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<User>(users));
            return new RequestResendActivationEmailCommandHandler(repo.Object, _identity.Object, _email.Object);
        }

        [Fact]
        public async Task Request_UnknownUser_ReturnsTrue_WithoutRevealingIt()
        {
            var ok = await PublicHandler().Handle(new RequestResendActivationEmailCommand { EmailOrUsername = "nadie" }, CancellationToken.None);

            Assert.True(ok);
            _identity.Verify(i => i.GenerateActivationTokenAsync(It.IsAny<User>()), Times.Never);
            _email.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task Request_ActiveUser_DoesNothing()
        {
            var ok = await PublicHandler(new User { Id = 1, Username = "ana", Email = "ana@test.com", IsActive = true })
                .Handle(new RequestResendActivationEmailCommand { EmailOrUsername = "ana" }, CancellationToken.None);

            Assert.True(ok);
            _identity.Verify(i => i.GenerateActivationTokenAsync(It.IsAny<User>()), Times.Never);
        }

        [Fact]
        public async Task Request_ByEmailIgnoringCase_InactiveUser_SendsActivation()
        {
            var ok = await PublicHandler(new User { Id = 1, Username = "ana", Email = "Ana@Test.com", IsActive = false })
                .Handle(new RequestResendActivationEmailCommand { EmailOrUsername = "ana@test.com" }, CancellationToken.None);

            Assert.True(ok);
            _identity.Verify(i => i.GenerateActivationTokenAsync(It.Is<User>(u => u.Id == 1)), Times.Once);
            _email.Verify(e => e.SendActivationEmailAsync("Ana@Test.com", Token, null), Times.Once);
        }
    }
}
