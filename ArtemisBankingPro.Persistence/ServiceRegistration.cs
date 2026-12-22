using ArtemisBankingPro.Application.Interfaces.Repositories;
using ArtemisBankingPro.Application.Interfaces.Services;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Domain.Interfaces.Repositories;
using ArtemisBankingPro.Persistence.Contexts;
using ArtemisBankingPro.Persistence.Identity;
using ArtemisBankingPro.Persistence.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ArtemisBankingPro.Persistence
{
    public static class ServiceRegistration
    {
        /// <summary>DbContext, repositorios y unidad de trabajo. Lo usan la WebApi y la WebApp.</summary>
        public static void AddPersistenceLayer(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));

            services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<ISavingsAccountRepository, SavingsAccountRepository>();
            services.AddScoped<ITransactionRepository, TransactionRepository>();
            services.AddScoped<ILoanRepository, LoanRepository>();
            services.AddScoped<ILoanInstallmentRepository, LoanInstallmentRepository>();
            services.AddScoped<ICreditCardRepository, CreditCardRepository>();
            services.AddScoped<ICreditCardConsumptionRepository, CreditCardConsumptionRepository>();
            services.AddScoped<IBeneficiaryRepository, BeneficiaryRepository>();
            services.AddScoped<ICommerceRepository, CommerceRepository>();
            services.AddScoped<IUnitOfWork, UnitOfWork>();

            services.AddArtemisIdentity();
        }

        /// <summary>ASP.NET Identity sobre las tablas Users, Roles y ConfirmationTokens.</summary>
        public static IdentityBuilder AddArtemisIdentity(this IServiceCollection services)
        {
            services.AddScoped<IIdentityService, IdentityService>();

            // Antes de AddIdentityCore, que solo registra los suyos si no hay otros.
            services.AddScoped<IPasswordHasher<User>, LegacyAwarePasswordHasher>();
            services.AddScoped<ILookupNormalizer, KeepAsIsNormalizer>();

            return services.AddIdentityCore<User>(options =>
                {
                    // Mismas reglas que ValidationRules.StrongPassword.
                    options.Password.RequiredLength = 6;
                    options.Password.RequireUppercase = true;
                    options.Password.RequireLowercase = true;
                    options.Password.RequireDigit = true;
                    options.Password.RequireNonAlphanumeric = true;

                    options.User.RequireUniqueEmail = true;
                    options.User.AllowedUserNameCharacters = string.Empty; // sin restricción, como hasta ahora

                    options.Lockout.MaxFailedAccessAttempts = 5;
                    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);

                    options.Tokens.EmailConfirmationTokenProvider = ConfirmationTokenProvider.ProviderName;
                    options.Tokens.PasswordResetTokenProvider = ConfirmationTokenProvider.ProviderName;
                })
                .AddRoles<Role>()
                .AddUserStore<UserStore>()
                .AddRoleStore<RoleStore>()
                .AddErrorDescriber<SpanishIdentityErrorDescriber>()
                .AddTokenProvider<ConfirmationTokenProvider>(ConfirmationTokenProvider.ProviderName);
        }
    }
}
