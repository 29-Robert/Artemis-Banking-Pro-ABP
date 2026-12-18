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
        private readonly Mock<IGenericRepository<ConfirmationToken>> _tokens = new();
        private readonly Mock<IEmailService> _email = new();
        private ConfirmationToken? _savedToken;

        public ResendActivationHandlersTests()
        {
            _tokens.Setup(r => r.AddAsync(It.IsAny<ConfirmationToken>()))
                .Callback<ConfirmationToken>(t => _savedToken = t)
                .ReturnsAsync((ConfirmationToken t) => t);
        }

        // ---------- ResendActivationEmailCommand (lo usa el administrador)

        private ResendActivationEmailCommandHandler AdminHandler(User? user)
        {
            var users = new Mock<IGenericRepository<User>>();
            users.Setup(r => r.GetByIdAsync(It.IsAny<int>())).ReturnsAsync(user!);
            return new ResendActivationEmailCommandHandler(users.Object, _tokens.Object, _email.Object);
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
            _tokens.Verify(r => r.AddAsync(It.IsAny<ConfirmationToken>()), Times.Never);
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
            Assert.NotNull(_savedToken);
            Assert.Equal(TokenType.Activacion, _savedToken!.Type);
            Assert.False(_savedToken.IsUsed);
            Assert.True(_savedToken.ExpirationDate > DateTime.UtcNow.AddHours(23));
            _email.Verify(e => e.SendActivationEmailAsync("a@test.com", _savedToken.Token,
                $"https://app/Account/Activate?token={_savedToken.Token}"), Times.Once);
        }

        [Fact]
        public async Task Resend_EmailFailure_StillReturnsTrue()
        {
            _email.Setup(e => e.SendActivationEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .ThrowsAsync(new Exception("SMTP caído"));
            var handler = AdminHandler(new User { Id = 1, IsActive = false, Email = "a@test.com" });

            Assert.True(await handler.Handle(new ResendActivationEmailCommand { UserId = 1 }, CancellationToken.None));
            _tokens.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        // ---------- RequestResendActivationEmailCommand (lo pide el propio usuario, sin login)

        private RequestResendActivationEmailCommandHandler PublicHandler(params User[] users)
        {
            var repo = new Mock<IUserRepository>();
            repo.Setup(r => r.GetByUsernameAsync(It.IsAny<string>()))
                .ReturnsAsync((string u) => Array.Find(users, x => x.Username == u)!);
            repo.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<User>(users));
            return new RequestResendActivationEmailCommandHandler(repo.Object, _tokens.Object, _email.Object);
        }

        [Fact]
        public async Task Request_UnknownUser_ReturnsTrue_WithoutRevealingIt()
        {
            var ok = await PublicHandler().Handle(new RequestResendActivationEmailCommand { EmailOrUsername = "nadie" }, CancellationToken.None);

            Assert.True(ok);
            _tokens.Verify(r => r.AddAsync(It.IsAny<ConfirmationToken>()), Times.Never);
            _email.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task Request_ActiveUser_DoesNothing()
        {
            var ok = await PublicHandler(new User { Id = 1, Username = "ana", Email = "ana@test.com", IsActive = true })
                .Handle(new RequestResendActivationEmailCommand { EmailOrUsername = "ana" }, CancellationToken.None);

            Assert.True(ok);
            _tokens.Verify(r => r.AddAsync(It.IsAny<ConfirmationToken>()), Times.Never);
        }

        [Fact]
        public async Task Request_ByEmailIgnoringCase_InactiveUser_SendsActivation()
        {
            var ok = await PublicHandler(new User { Id = 1, Username = "ana", Email = "Ana@Test.com", IsActive = false })
                .Handle(new RequestResendActivationEmailCommand { EmailOrUsername = "ana@test.com" }, CancellationToken.None);

            Assert.True(ok);
            Assert.Equal(1, _savedToken!.UserId);
            Assert.Equal(TokenType.Activacion, _savedToken.Type);
            _email.Verify(e => e.SendActivationEmailAsync("Ana@Test.com", _savedToken.Token, null), Times.Once);
        }
    }
}
