using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Application.Features.Users.Commands.ActivateUser;
using ArtemisBankingPro.Application.Features.Users.Commands.ResetPassword;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ArtemisBankingPro.Tests.Identity
{
    /// <summary>ASP.NET Identity real (sin mocks) sobre las tablas del proyecto, en SQLite.</summary>
    public class IdentityServiceTests : IntegrationTestBase
    {
        private const string Password = "Clave123!";
        private readonly IIdentityService _identity;
        private readonly UserManager<User> _userManager;
        private readonly RoleManager<Role> _roleManager;

        public IdentityServiceTests()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(DbContext);
            services.AddArtemisIdentity();
            var provider = services.BuildServiceProvider().CreateScope().ServiceProvider;
            _identity = provider.GetRequiredService<IIdentityService>();
            _userManager = provider.GetRequiredService<UserManager<User>>();
            _roleManager = provider.GetRequiredService<RoleManager<Role>>();
        }

        private async Task<User> NewUserAsync(string name = "ana", bool active = true, string? bcryptPassword = null)
        {
            var user = new User { FirstName = "Ana", LastName = "Prueba", Username = name, Email = $"{name}@test.com", Cedula = name, RoleId = (int)Roles.Cliente, IsActive = active };
            await _identity.CreateAsync(user, Password);
            if (bcryptPassword != null)
            {
                // Como quedaron los usuarios creados antes de Identity.
                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(bcryptPassword);
                user.SecurityStamp = null;
                await DbContext.SaveChangesAsync();
            }
            return user;
        }

        private Task<User> ReloadAsync(User user) => DbContext.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id);
        private Task<ConfirmationToken> TokenAsync(string token) => DbContext.ConfirmationTokens.AsNoTracking().SingleAsync(t => t.Token == token);
        private async Task<CredentialStatus> LoginAsync(string password, string name = "ana") => (await _identity.CheckCredentialsAsync(name, password)).Status;

        // ---------------- Contraseñas e inicio de sesión

        [Fact]
        public async Task Login_ReturnsUserWithRole_OnlyWhenCredentialsAreValid()
        {
            await NewUserAsync();

            var ok = await _identity.CheckCredentialsAsync("ana", Password);
            Assert.Equal(CredentialStatus.Valid, ok.Status);
            Assert.Equal("Cliente", ok.User!.Role.Name);

            var wrong = await _identity.CheckCredentialsAsync("ana", "Otra123!");
            Assert.Equal(CredentialStatus.Invalid, wrong.Status);
            Assert.Null(wrong.User);
            Assert.Equal(CredentialStatus.Invalid, await LoginAsync(Password, "nadie"));
        }

        [Fact]
        public async Task Login_WithOldBcryptPassword_Works_AndUpgradesTheHash()
        {
            var user = await NewUserAsync(bcryptPassword: "Vieja123!");

            Assert.Equal(CredentialStatus.Invalid, await LoginAsync("Mala123!"));
            Assert.StartsWith("$2", (await ReloadAsync(user)).PasswordHash);

            Assert.Equal(CredentialStatus.Valid, await LoginAsync("Vieja123!"));
            Assert.False((await ReloadAsync(user)).PasswordHash.StartsWith("$2"));
            Assert.Equal(CredentialStatus.Valid, await LoginAsync("Vieja123!"));
        }

        [Fact]
        public async Task Login_InactiveUser_IsOnlyRevealedWithTheRightPassword()
        {
            await NewUserAsync(active: false);

            Assert.Equal(CredentialStatus.Invalid, await LoginAsync("Mala123!"));
            Assert.Equal(CredentialStatus.Inactive, await LoginAsync(Password));
        }

        [Fact]
        public async Task Login_FiveFailures_LocksTheAccount_UntilTheLockoutEnds()
        {
            var user = await NewUserAsync();

            for (var i = 0; i < 4; i++) Assert.Equal(CredentialStatus.Invalid, await LoginAsync("Mala123!"));
            Assert.Equal(CredentialStatus.LockedOut, await LoginAsync("Mala123!"));
            Assert.Equal(CredentialStatus.LockedOut, await LoginAsync(Password)); // ni con la correcta

            user.LockoutEnd = DateTimeOffset.UtcNow.AddSeconds(-1);
            await DbContext.SaveChangesAsync();
            Assert.Equal(CredentialStatus.Valid, await LoginAsync(Password));
        }

        [Fact]
        public async Task Login_Success_ResetsTheFailureCount()
        {
            var user = await NewUserAsync();
            for (var i = 0; i < 4; i++) await LoginAsync("Mala123!");

            Assert.Equal(CredentialStatus.Valid, await LoginAsync(Password));
            Assert.Equal(0, (await ReloadAsync(user)).AccessFailedCount);
        }

        // ---------------- Usuarios y roles

        [Theory]
        [InlineData("corta", "al menos")]
        [InlineData("sinmayuscula1!", "mayúscula")]
        [InlineData("SinNumero!", "número")]
        public async Task Create_WeakPassword_Throws_InSpanish_AndSavesNothing(string password, string expected)
        {
            var user = new User { FirstName = "A", LastName = "B", Username = "x", Email = "x@test.com", Cedula = "x", RoleId = 3 };

            var ex = await Assert.ThrowsAsync<BusinessException>(() => _identity.CreateAsync(user, password));

            Assert.Contains(expected, ex.Message);
            Assert.False(await DbContext.Users.AnyAsync(u => u.Username == "x"));
        }

        [Fact]
        public async Task Create_DuplicateUsernameOrEmail_Throws()
        {
            await NewUserAsync();

            await Assert.ThrowsAsync<BusinessException>(() => _identity.CreateAsync(
                new User { FirstName = "A", LastName = "B", Username = "ana", Email = "otra@test.com", Cedula = "2", RoleId = 3 }, Password));
            await Assert.ThrowsAsync<BusinessException>(() => _identity.CreateAsync(
                new User { FirstName = "A", LastName = "B", Username = "otra", Email = "ana@test.com", Cedula = "3", RoleId = 3 }, Password));
        }

        [Fact]
        public async Task Update_WithoutPassword_KeepsHashAndSession_WithPassword_ChangesBoth()
        {
            var user = await NewUserAsync();
            var before = await ReloadAsync(user);

            user.FirstName = "Nueva";
            await _identity.UpdateAsync(user);
            var renamed = await ReloadAsync(user);
            Assert.Equal("Nueva", renamed.FirstName);
            Assert.Equal(before.PasswordHash, renamed.PasswordHash);
            Assert.Equal(before.SecurityStamp, renamed.SecurityStamp);

            await _identity.UpdateAsync(user, "Nueva123!");
            Assert.NotEqual(before.SecurityStamp, (await ReloadAsync(user)).SecurityStamp);
            Assert.Equal(CredentialStatus.Invalid, await LoginAsync(Password));
            Assert.Equal(CredentialStatus.Valid, await LoginAsync("Nueva123!"));
        }

        [Fact]
        public async Task SetActive_ChangesTheSecurityStamp_SoOpenSessionsEnd()
        {
            var user = await NewUserAsync();
            var stamp = (await ReloadAsync(user)).SecurityStamp;

            await _identity.SetActiveAsync(user, false);

            var saved = await ReloadAsync(user);
            Assert.False(saved.IsActive);
            Assert.NotEqual(stamp, saved.SecurityStamp);
        }

        [Fact]
        public async Task Roles_AreManagedByIdentity_OverTheRolesTable()
        {
            var user = await NewUserAsync();

            Assert.Equal("Cliente", Assert.Single(await _userManager.GetRolesAsync(user)));
            Assert.True(await _userManager.IsInRoleAsync(user, "Cliente"));
            Assert.True(await _roleManager.RoleExistsAsync("Administrador"));
            Assert.False(await _roleManager.RoleExistsAsync("Inventado"));
            Assert.Contains(await _userManager.GetUsersInRoleAsync("Cliente"), u => u.Id == user.Id);

            Assert.True((await _userManager.AddToRoleAsync(user, "Cajero")).Succeeded);
            Assert.Equal((int)Roles.Cajero, (await ReloadAsync(user)).RoleId);
        }

        // ---------------- Activación

        [Fact]
        public async Task Activate_ValidToken_ActivatesOnce()
        {
            var user = await NewUserAsync(active: false);
            var token = await _identity.GenerateActivationTokenAsync(user);
            var stored = await TokenAsync(token);
            Assert.Equal(TokenType.Activacion, stored.Type);
            Assert.Equal(user.Id, stored.UserId);
            Assert.True(stored.ExpirationDate > DateTime.UtcNow.AddHours(23));

            await new ActivateUserCommandHandler(_identity).Handle(new ActivateUserCommand { Token = token }, CancellationToken.None);

            Assert.True((await ReloadAsync(user)).IsActive);
            Assert.True((await TokenAsync(token)).IsUsed);
            var again = await Assert.ThrowsAsync<BusinessException>(() => _identity.ActivateAsync(token));
            Assert.Contains("ya fue utilizado", again.Message);
        }

        [Fact]
        public async Task Activate_SpendsTheOtherPendingLinksToo()
        {
            var user = await NewUserAsync(active: false);
            var first = await _identity.GenerateActivationTokenAsync(user);
            var second = await _identity.GenerateActivationTokenAsync(user);
            Assert.NotEqual(first, second);

            await _identity.ActivateAsync(second);
            await _identity.SetActiveAsync(user, false); // el administrador lo desactiva

            await Assert.ThrowsAsync<BusinessException>(() => _identity.ActivateAsync(first));
            Assert.False((await ReloadAsync(user)).IsActive);
        }

        [Fact]
        public async Task Activate_UnknownExpiredOrResetToken_Throws()
        {
            var user = await NewUserAsync(active: false);

            Assert.Contains("inválido", (await Assert.ThrowsAsync<BusinessException>(() => _identity.ActivateAsync("no-existe"))).Message);

            var reset = await _identity.GeneratePasswordResetTokenAsync(user);
            Assert.Contains("inválido", (await Assert.ThrowsAsync<BusinessException>(() => _identity.ActivateAsync(reset))).Message);

            var expired = await _identity.GenerateActivationTokenAsync(user);
            await ExpireAsync(expired);
            Assert.Contains("expirado", (await Assert.ThrowsAsync<BusinessException>(() => _identity.ActivateAsync(expired))).Message);

            Assert.False((await ReloadAsync(user)).IsActive);
        }

        // ---------------- Restablecimiento

        [Fact]
        public async Task ResetPassword_ValidToken_ChangesPassword_ReactivatesAndUnlocks_Once()
        {
            var user = await NewUserAsync();
            for (var i = 0; i < 5; i++) await LoginAsync("Mala123!");
            await _identity.SetActiveAsync(user, false);
            var token = await _identity.GeneratePasswordResetTokenAsync(user);
            var other = await _identity.GeneratePasswordResetTokenAsync(user);
            Assert.Equal(TokenType.RestablecimientoContrasena, (await TokenAsync(token)).Type);

            await new ResetPasswordCommandHandler(_identity).Handle(
                new ResetPasswordCommand { Token = token, NewPassword = "Nueva123!", UserId = user.Id }, CancellationToken.None);

            Assert.Equal(CredentialStatus.Valid, await LoginAsync("Nueva123!"));
            Assert.Equal(CredentialStatus.Invalid, await LoginAsync(Password));
            await Assert.ThrowsAsync<BusinessException>(() => _identity.ResetPasswordAsync(token, "Otra123!"));
            await Assert.ThrowsAsync<BusinessException>(() => _identity.ResetPasswordAsync(other, "Otra123!"));
        }

        [Fact]
        public async Task ResetPassword_OtherUser_Expired_OrActivationToken_Throws()
        {
            var user = await NewUserAsync();
            var token = await _identity.GeneratePasswordResetTokenAsync(user);
            Assert.Contains("no pertenece", (await Assert.ThrowsAsync<BusinessException>(() => _identity.ResetPasswordAsync(token, "Nueva123!", user.Id + 1))).Message);

            await ExpireAsync(token);
            await Assert.ThrowsAsync<BusinessException>(() => _identity.ResetPasswordAsync(token, "Nueva123!"));

            var activation = await _identity.GenerateActivationTokenAsync(user);
            await Assert.ThrowsAsync<BusinessException>(() => _identity.ResetPasswordAsync(activation, "Nueva123!"));

            Assert.Equal(CredentialStatus.Valid, await LoginAsync(Password));
        }

        [Fact]
        public async Task ResetPassword_WeakPassword_Throws_AndTheTokenCanStillBeUsed()
        {
            var user = await NewUserAsync();
            var token = await _identity.GeneratePasswordResetTokenAsync(user);

            await Assert.ThrowsAsync<BusinessException>(() => _identity.ResetPasswordAsync(token, "debil"));
            Assert.False((await TokenAsync(token)).IsUsed);

            await _identity.ResetPasswordAsync(token, "Nueva123!");
            Assert.Equal(CredentialStatus.Valid, await LoginAsync("Nueva123!"));
        }

        private async Task ExpireAsync(string token)
        {
            var stored = await DbContext.ConfirmationTokens.SingleAsync(t => t.Token == token);
            stored.ExpirationDate = DateTime.UtcNow.AddMinutes(-1);
            await DbContext.SaveChangesAsync();
        }
    }
}
