using System.Security.Cryptography;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Persistence.Contexts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ArtemisBankingPro.Persistence.Identity
{
    /// <summary>
    /// Contraseñas en el formato de Identity. Acepta también las creadas antes con BCrypt y avisa
    /// a Identity para que las guarde en el formato nuevo cuando el usuario inicia sesión.
    /// </summary>
    public class LegacyAwarePasswordHasher : PasswordHasher<User>
    {
        public override PasswordVerificationResult VerifyHashedPassword(User user, string hashedPassword, string providedPassword)
        {
            if (!hashedPassword.StartsWith("$2", StringComparison.Ordinal))
                return base.VerifyHashedPassword(user, hashedPassword, providedPassword);

            return BCrypt.Net.BCrypt.Verify(providedPassword, hashedPassword)
                ? PasswordVerificationResult.SuccessRehashNeeded
                : PasswordVerificationResult.Failed;
        }
    }

    /// <summary>Busca nombres y correos tal como se escribieron: la base de datos decide si distingue mayúsculas.</summary>
    public class KeepAsIsNormalizer : ILookupNormalizer
    {
        public string? NormalizeName(string? name) => name;
        public string? NormalizeEmail(string? email) => email;
    }

    /// <summary>
    /// Tokens de activación y restablecimiento guardados en ConfirmationTokens:
    /// únicos, asociados a un usuario, de un solo uso y con vencimiento.
    /// </summary>
    public class ConfirmationTokenProvider(ApplicationDbContext dbContext) : IUserTwoFactorTokenProvider<User>
    {
        public const string ProviderName = "ConfirmationTokens";

        public async Task<string> GenerateAsync(string purpose, UserManager<User> manager, User user)
        {
            var type = TypeFor(purpose);
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            dbContext.ConfirmationTokens.Add(new ConfirmationToken
            {
                UserId = user.Id,
                Token = token,
                Type = type,
                ExpirationDate = DateTime.UtcNow.Add(type == TokenType.Activacion ? TimeSpan.FromHours(24) : TimeSpan.FromMinutes(30))
            });
            await dbContext.SaveChangesAsync();
            return token;
        }

        public Task<bool> ValidateAsync(string purpose, string token, UserManager<User> manager, User user)
        {
            var type = TypeFor(purpose);
            var now = DateTime.UtcNow;
            return dbContext.ConfirmationTokens.AnyAsync(t =>
                t.Token == token && t.UserId == user.Id && t.Type == type && !t.IsUsed && t.ExpirationDate > now);
        }

        public Task<bool> CanGenerateTwoFactorTokenAsync(UserManager<User> manager, User user) => Task.FromResult(false);

        private static TokenType TypeFor(string purpose) => purpose switch
        {
            UserManager<User>.ConfirmEmailTokenPurpose => TokenType.Activacion,
            UserManager<User>.ResetPasswordTokenPurpose => TokenType.RestablecimientoContrasena,
            _ => throw new NotSupportedException($"Tipo de token no admitido: {purpose}.")
        };
    }

    /// <summary>Mensajes de Identity en español.</summary>
    public class SpanishIdentityErrorDescriber : IdentityErrorDescriber
    {
        private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };

        public override IdentityError DefaultError() => Error(nameof(DefaultError), "No se pudo completar la operación.");
        public override IdentityError InvalidToken() => Error(nameof(InvalidToken), "El enlace no es válido o ha expirado.");
        public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), "El nombre de usuario ya está en uso.");
        public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), "El correo electrónico ya está en uso.");
        public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), "El nombre de usuario no es válido.");
        public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), "El correo electrónico no es válido.");
        public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), $"La contraseña debe tener al menos {length} caracteres.");
        public override IdentityError PasswordRequiresNonAlphanumeric() => Error(nameof(PasswordRequiresNonAlphanumeric), "La contraseña debe contener al menos un carácter especial.");
        public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), "La contraseña debe contener al menos un número.");
        public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), "La contraseña debe contener al menos una letra minúscula.");
        public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), "La contraseña debe contener al menos una letra mayúscula.");
    }
}
