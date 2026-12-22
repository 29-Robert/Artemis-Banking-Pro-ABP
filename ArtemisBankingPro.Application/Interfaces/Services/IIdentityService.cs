using ArtemisBankingPro.Domain.Entities;

namespace ArtemisBankingPro.Application.Interfaces.Services
{
    public enum CredentialStatus
    {
        Valid,
        Invalid,
        Inactive,
        LockedOut
    }

    /// <summary>Resultado de comprobar usuario y contraseña. User solo viene cuando el estado es Valid.</summary>
    public record CredentialCheck(CredentialStatus Status, User? User = null);

    /// <summary>
    /// Usuarios, contraseñas, activación y restablecimiento mediante ASP.NET Identity.
    /// Los errores que debe ver el usuario se lanzan como BusinessException.
    /// </summary>
    public interface IIdentityService
    {
        /// <summary>Cuenta los intentos fallidos y bloquea temporalmente al usuario si hay demasiados.</summary>
        Task<CredentialCheck> CheckCredentialsAsync(string username, string password);

        Task CreateAsync(User user, string password);

        /// <summary>Guarda los datos del usuario. Si hay contraseña nueva, cierra sus sesiones abiertas.</summary>
        Task UpdateAsync(User user, string? newPassword = null);

        /// <summary>Activa o desactiva al usuario y cierra sus sesiones abiertas.</summary>
        Task SetActiveAsync(User user, bool isActive);

        Task<string> GenerateActivationTokenAsync(User user);
        Task ActivateAsync(string token);

        Task<string> GeneratePasswordResetTokenAsync(User user);

        /// <summary>Cambia la contraseña y reactiva la cuenta. userId, si viene, debe ser el dueño del token.</summary>
        Task ResetPasswordAsync(string token, string newPassword, int? userId = null);
    }
}
