using ArtemisBankingPro.Infrastructure.ErrorHandling;
using Microsoft.AspNetCore.Diagnostics;

namespace ArtemisBankingPro.WebApi.Middlewares
{
    /// <summary>
    /// Global Exception Handler de la API: toda excepción no controlada se registra y se responde
    /// con Problem Details (RFC 7807).
    /// </summary>
    public class GlobalExceptionHandler : IExceptionHandler
    {
        private readonly ILogger<GlobalExceptionHandler> _logger;

        public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
        {
            _logger = logger;
        }

        public async ValueTask<bool> TryHandleAsync(
            HttpContext httpContext,
            Exception exception,
            CancellationToken cancellationToken)
        {
            var problemDetails = ExceptionProblemDetailsMapper.Map(exception);
            ExceptionProblemDetailsMapper.Log(_logger, exception, problemDetails, httpContext);
            ExceptionProblemDetailsMapper.Enrich(problemDetails, httpContext);

            httpContext.Response.StatusCode = problemDetails.Status!.Value;

            await httpContext.Response
                .WriteAsJsonAsync(problemDetails, options: null, contentType: "application/problem+json", cancellationToken);

            return true;
        }
    }
}
