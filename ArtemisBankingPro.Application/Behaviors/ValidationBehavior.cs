using FluentValidation;
using MediatR;

namespace ArtemisBankingPro.Application.Behaviors
{
    public class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators) : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
    {
        private readonly IEnumerable<IValidator<TRequest>> _validators = validators;

        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            if (_validators.Any())
            {
                var context = new ValidationContext<TRequest>(request);
                var validationResults = await Task.WhenAll(_validators.Select(v => v.ValidateAsync(context, cancellationToken)));
                var failures = validationResults.SelectMany(r => r.Errors).Where(f => f != null).ToList();

                if (failures.Count != 0)
                {
                    // Mensaje legible (la WebApp lo muestra tal cual); la API usa Errors para el detalle.
                    var message = string.Join(" ", failures.Select(f => f.ErrorMessage).Distinct());
                    throw new ValidationException(message, failures);
                }
            }
            return await next(cancellationToken);
        }
    }
}