using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Persistence.Contexts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ArtemisBankingPro.Persistence.Identity
{
    /// <summary>Almacén de roles de ASP.NET Identity sobre la tabla Roles existente.</summary>
    public sealed class RoleStore(ApplicationDbContext dbContext) : IRoleStore<Role>
    {
        public async Task<IdentityResult> CreateAsync(Role role, CancellationToken cancellationToken)
        {
            dbContext.Roles.Add(role);
            await dbContext.SaveChangesAsync(cancellationToken);
            return IdentityResult.Success;
        }

        public async Task<IdentityResult> UpdateAsync(Role role, CancellationToken cancellationToken)
        {
            if (dbContext.Entry(role).State == EntityState.Detached) dbContext.Roles.Update(role);
            await dbContext.SaveChangesAsync(cancellationToken);
            return IdentityResult.Success;
        }

        public async Task<IdentityResult> DeleteAsync(Role role, CancellationToken cancellationToken)
        {
            dbContext.Roles.Remove(role);
            await dbContext.SaveChangesAsync(cancellationToken);
            return IdentityResult.Success;
        }

        public Task<Role?> FindByIdAsync(string roleId, CancellationToken cancellationToken)
            => int.TryParse(roleId, out var id)
                ? dbContext.Roles.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
                : Task.FromResult<Role?>(null);

        public Task<Role?> FindByNameAsync(string normalizedRoleName, CancellationToken cancellationToken)
            => dbContext.Roles.FirstOrDefaultAsync(r => r.Name == normalizedRoleName, cancellationToken);

        public Task<string> GetRoleIdAsync(Role role, CancellationToken cancellationToken) => Task.FromResult(role.Id.ToString());
        public Task<string?> GetRoleNameAsync(Role role, CancellationToken cancellationToken) => Task.FromResult<string?>(role.Name);
        public Task<string?> GetNormalizedRoleNameAsync(Role role, CancellationToken cancellationToken) => Task.FromResult<string?>(role.Name);
        public Task SetNormalizedRoleNameAsync(Role role, string? normalizedName, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SetRoleNameAsync(Role role, string? roleName, CancellationToken cancellationToken)
        {
            role.Name = roleName!;
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            // El DbContext lo libera el contenedor de dependencias.
        }
    }
}
