using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Persistence.Contexts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ArtemisBankingPro.Persistence.Identity
{
    public class IdentityService(UserManager<User> userManager, ApplicationDbContext dbContext) : IIdentityService
    {
        public async Task<CredentialCheck> CheckCredentialsAsync(string username, string password)
        {
            var user = await userManager.FindByNameAsync(username);
            if (user == null) return new CredentialCheck(CredentialStatus.Invalid);
            if (await userManager.IsLockedOutAsync(user)) return new CredentialCheck(CredentialStatus.LockedOut);

            if (!await userManager.CheckPasswordAsync(user, password))
            {
                await userManager.AccessFailedAsync(user);
                return new CredentialCheck(await userManager.IsLockedOutAsync(user) ? CredentialStatus.LockedOut : CredentialStatus.Invalid);
            }

            await userManager.ResetAccessFailedCountAsync(user);

            // Después de la contraseña: quien no la conoce no debe enterarse de que la cuenta está inactiva.
            return user.IsActive ? new CredentialCheck(CredentialStatus.Valid, user) : new CredentialCheck(CredentialStatus.Inactive);
        }

        public async Task CreateAsync(User user, string password) => Ensure(await userManager.CreateAsync(user, password));

        public async Task UpdateAsync(User user, string? newPassword = null)
        {
            if (string.IsNullOrEmpty(newPassword))
            {
                Ensure(await userManager.UpdateAsync(user));
                return;
            }

            foreach (var validator in userManager.PasswordValidators)
                Ensure(await validator.ValidateAsync(userManager, user, newPassword));

            user.PasswordHash = userManager.PasswordHasher.HashPassword(user, newPassword);
            Ensure(await userManager.UpdateSecurityStampAsync(user)); // guarda también los demás cambios
        }

        public async Task SetActiveAsync(User user, bool isActive)
        {
            user.IsActive = isActive;
            Ensure(await userManager.UpdateSecurityStampAsync(user));
        }

        public Task<string> GenerateActivationTokenAsync(User user) => userManager.GenerateEmailConfirmationTokenAsync(user);

        public async Task ActivateAsync(string token)
        {
            var stored = await FindTokenAsync(token, TokenType.Activacion)
                ?? throw new BusinessException("El token de activación es inválido o no existe.");
            if (stored.IsUsed) throw new BusinessException("Este token ya fue utilizado anteriormente.");
            if (stored.ExpirationDate <= DateTime.UtcNow) throw new BusinessException("El token de activación ha expirado. Solicite uno nuevo.");

            var user = await FindOwnerAsync(stored);
            if (user.IsActive) throw new BusinessException("Esta cuenta ya ha sido activada.");

            await ConsumeAsync(stored, () => userManager.ConfirmEmailAsync(user, stored.Token));
        }

        public Task<string> GeneratePasswordResetTokenAsync(User user) => userManager.GeneratePasswordResetTokenAsync(user);

        public async Task ResetPasswordAsync(string token, string newPassword, int? userId = null)
        {
            var stored = await FindTokenAsync(token, TokenType.RestablecimientoContrasena);
            if (stored == null || stored.IsUsed || stored.ExpirationDate <= DateTime.UtcNow)
                throw new BusinessException("El enlace de restablecimiento ha expirado o no es válido.");
            if (userId.HasValue && stored.UserId != userId.Value)
                throw new BusinessException("El token no pertenece al usuario indicado.");

            var user = await FindOwnerAsync(stored);
            await ConsumeAsync(stored, async () =>
            {
                var result = await userManager.ResetPasswordAsync(user, stored.Token, newPassword);
                if (!result.Succeeded) return result;

                user.IsActive = true;
                user.LockoutEnd = null;
                user.AccessFailedCount = 0;
                return await userManager.UpdateAsync(user);
            });
        }

        private Task<ConfirmationToken?> FindTokenAsync(string token, TokenType type)
            => dbContext.ConfirmationTokens.FirstOrDefaultAsync(t => t.Token == token && t.Type == type);

        private async Task<User> FindOwnerAsync(ConfirmationToken token)
            => await userManager.FindByIdAsync(token.UserId.ToString()) ?? throw new BusinessException("Usuario no encontrado.");

        /// <summary>
        /// Ejecuta la operación y gasta el token, junto con los demás del mismo tipo que tuviera pendientes el usuario.
        /// Todo ocurre en una transacción: si algo falla, ni la cuenta cambia ni el token se pierde.
        /// </summary>
        private async Task ConsumeAsync(ConfirmationToken token, Func<Task<IdentityResult>> operation)
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync();
            Ensure(await operation());

            var pending = await dbContext.ConfirmationTokens
                .Where(t => t.UserId == token.UserId && t.Type == token.Type && !t.IsUsed)
                .ToListAsync();
            foreach (var item in pending) item.IsUsed = true;
            await dbContext.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        private static void Ensure(IdentityResult result)
        {
            if (!result.Succeeded)
                throw new BusinessException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }
}
