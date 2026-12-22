using System.Reflection;
using ArtemisBankingPro.Application.Behaviors;
using ArtemisBankingPro.Application.Interfaces.Services; 
using ArtemisBankingPro.Application.Services;           
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace ArtemisBankingPro.Application
{
    public static class ServiceRegistration
    {
        public static void AddApplicationLayer(this IServiceCollection services)
        {
            services.AddAutoMapper(config => config.AddMaps(Assembly.GetExecutingAssembly()));

            services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

            services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly()));

            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

            // Servicios de negocio: Scoped, igual que los repositorios y el DbContext que usan.
            services.AddScoped(typeof(IGenericService<>), typeof(GenericService<>));
            services.AddScoped<ISavingsAccountService, SavingsAccountService>();
            services.AddScoped<ITransactionService, TransactionService>();
            services.AddScoped<ICreditCardService, CreditCardService>();
            services.AddScoped<ILoanService, LoanService>();
            services.AddScoped<IBeneficiaryService, BeneficiaryService>();
            services.AddScoped<ICashierService, CashierService>();
            services.AddScoped<ICommerceService, CommerceService>();
            services.AddScoped<IPaymentService, PaymentService>();
        }
    }
}