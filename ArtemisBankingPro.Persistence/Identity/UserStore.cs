using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Persistence.Contexts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ArtemisBankingPro.Persistence.Identity
{
    /// <summary>
    /// Almacén de ASP.NET Identity sobre la tabla Users existente.
    /// - Cada usuario tiene un solo rol (RoleId).
    /// - "Correo confirmado" en Identity equivale a IsActive: la cuenta se activa con el enlace del correo.
    /// - No hay columnas normalizadas: SQL Server ya compara sin distinguir mayúsculas (ver KeepAsIsNormalizer).
    /// </summary>
    public sealed class UserStore(ApplicationDbContext dbContext) :
        IUserPasswordStore<User>,
        IUserRoleStore<User>,
        IUserEmailStore<User>,
        IUserSecurityStampStore<User>,
        IUserLockoutStore<User>
    {
        private IQueryable<User> Users => dbContext.Users.Include(u => u.Role);

        // ---------------- Usuario

        public async Task<IdentityResult> CreateAsync(User user, CancellationToken cancellationToken)
        {
            dbContext.Users.Add(user);
            await dbContext.SaveChangesAsync(cancellationToken);
            return IdentityResult.Success;
        }

        public async Task<IdentityResult> UpdateAsync(User user, CancellationToken cancellationToken)
        {
            if (dbContext.Entry(user).State == EntityState.Detached) dbContext.Users.Update(user);
            await dbContext.SaveChangesAsync(cancellationToken);
            return IdentityResult.Success;
        }

        public async Task<IdentityResult> DeleteAsync(User user, CancellationToken cancellationToken)
        {
            dbContext.Users.Remove(user);
            await dbContext.SaveChangesAsync(cancellationToken);
            return IdentityResult.Success;
        }

        public Task<User?> FindByIdAsync(string userId, CancellationToken cancellationToken)
            => int.TryParse(userId, out var id)
                ? Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken)
                : Task.FromResult<User?>(null);

        public Task<User?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken)
            => Users.FirstOrDefaultAsync(u => u.Username == normalizedUserName, cancellationToken);

        public Task<string> GetUserIdAsync(User user, CancellationToken cancellationToken) => Task.FromResult(user.Id.ToString());
        public Task<string?> GetUserNameAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.Username);
        public Task<string?> GetNormalizedUserNameAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.Username);
        public Task SetNormalizedUserNameAsync(User user, string? normalizedName, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SetUserNameAsync(User user, string? userName, CancellationToken cancellationToken)
        {
            user.Username = userName!;
            return Task.CompletedTask;
        }

        // ---------------- Contraseña y sello de seguridad

        public Task<string?> GetPasswordHashAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.PasswordHash);
        public Task<bool> HasPasswordAsync(User user, CancellationToken cancellationToken) => Task.FromResult(!string.IsNullOrEmpty(user.PasswordHash));

        public Task SetPasswordHashAsync(User user, string? passwordHash, CancellationToken cancellationToken)
        {
            user.PasswordHash = passwordHash!;
            return Task.CompletedTask;
        }

        // Los usuarios anteriores a Identity no tienen sello hasta que cambia algo en su cuenta.
        public Task<string?> GetSecurityStampAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.SecurityStamp ?? string.Empty);

        public Task SetSecurityStampAsync(User user, string stamp, CancellationToken cancellationToken)
        {
            user.SecurityStamp = stamp;
            return Task.CompletedTask;
        }

        // ---------------- Correo

        public Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
            => Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);

        public Task<string?> GetEmailAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.Email);
        public Task<string?> GetNormalizedEmailAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.Email);
        public Task SetNormalizedEmailAsync(User user, string? normalizedEmail, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<bool> GetEmailConfirmedAsync(User user, CancellationToken cancellationToken) => Task.FromResult(user.IsActive);

        public Task SetEmailAsync(User user, string? email, CancellationToken cancellationToken)
        {
            user.Email = email!;
            return Task.CompletedTask;
        }

        public Task SetEmailConfirmedAsync(User user, bool confirmed, CancellationToken cancellationToken)
        {
            user.IsActive = confirmed;
            return Task.CompletedTask;
        }

        // ---------------- Bloqueo por intentos fallidos

        public Task<DateTimeOffset?> GetLockoutEndDateAsync(User user, CancellationToken cancellationToken) => Task.FromResult(user.LockoutEnd);
        public Task<int> GetAccessFailedCountAsync(User user, CancellationToken cancellationToken) => Task.FromResult(user.AccessFailedCount);
        public Task<bool> GetLockoutEnabledAsync(User user, CancellationToken cancellationToken) => Task.FromResult(true);
        public Task SetLockoutEnabledAsync(User user, bool enabled, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<int> IncrementAccessFailedCountAsync(User user, CancellationToken cancellationToken) => Task.FromResult(++user.AccessFailedCount);

        public Task SetLockoutEndDateAsync(User user, DateTimeOffset? lockoutEnd, CancellationToken cancellationToken)
        {
            user.LockoutEnd = lockoutEnd;
            return Task.CompletedTask;
        }

        public Task ResetAccessFailedCountAsync(User user, CancellationToken cancellationToken)
        {
            user.AccessFailedCount = 0;
            return Task.CompletedTask;
        }

        // ---------------- Rol

        public Task<IList<string>> GetRolesAsync(User user, CancellationToken cancellationToken)
            => Task.FromResult<IList<string>>(new List<string> { RoleName(user) });

        public Task<bool> IsInRoleAsync(User user, string normalizedRoleName, CancellationToken cancellationToken)
            => Task.FromResult(string.Equals(RoleName(user), normalizedRoleName, StringComparison.OrdinalIgnoreCase));

        public async Task<IList<User>> GetUsersInRoleAsync(string normalizedRoleName, CancellationToken cancellationToken)
            => await Users.Where(u => u.Role.Name == normalizedRoleName).ToListAsync(cancellationToken);

        /// <summary>Un usuario tiene un solo rol: asignar uno reemplaza el anterior.</summary>
        public async Task AddToRoleAsync(User user, string normalizedRoleName, CancellationToken cancellationToken)
        {
            var role = await dbContext.Roles.FirstOrDefaultAsync(r => r.Name == normalizedRoleName, cancellationToken)
                ?? throw new InvalidOperationException($"El rol {normalizedRoleName} no existe.");
            user.RoleId = role.Id;
            user.Role = role;
        }

        public Task RemoveFromRoleAsync(User user, string normalizedRoleName, CancellationToken cancellationToken)
            => throw new NotSupportedException("Todo usuario debe tener un rol: asigne el nuevo en lugar de quitar el actual.");

        private static string RoleName(User user) => user.Role?.Name ?? ((Roles)user.RoleId).ToString();

        public void Dispose()
        {
            // El DbContext lo libera el contenedor de dependencias.
        }
    }
}
