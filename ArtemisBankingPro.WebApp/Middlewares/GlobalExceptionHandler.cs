using ArtemisBankingPro.Infrastructure.ErrorHandling;
using Microsoft.AspNetCore.Diagnostics;

namespace ArtemisBankingPro.WebApp.Middlewares
{
    /// <summary>
    /// Global Exception Handler de la WebApp. Toda excepción no controlada se registra y se traduce
    /// a Problem Details (RFC 7807):
    ///  - si el cliente pide JSON (fetch/AJAX), se responde application/problem+json;
    ///  - si es una navegación normal, se deja el Problem Details en HttpContext.Items y
    ///    UseExceptionHandler("/Home/Error") muestra la página de error con esos datos.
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
            var originalPath = httpContext.Features.Get<IExceptionHandlerPathFeature>()?.Path ?? httpContext.Request.Path;

            var problemDetails = ExceptionProblemDetailsMapper.Map(exception);
            ExceptionProblemDetailsMapper.Log(_logger, exception, problemDetails, httpContext, originalPath);
            ExceptionProblemDetailsMapper.Enrich(problemDetails, httpContext, originalPath);

            if (WantsJson(httpContext.Request))
            {
                httpContext.Response.StatusCode = problemDetails.Status!.Value;
                await httpContext.Response
                    .WriteAsJsonAsync(problemDetails, options: null, contentType: "application/problem+json", cancellationToken);
                return true;
            }

            // La página de error (HomeController.Error) lo toma de aquí.
            httpContext.Items[ExceptionProblemDetailsMapper.ProblemDetailsItemKey] = problemDetails;
            return false;
        }

        public static bool WantsJson(HttpRequest request)
        {
            var accept = request.Headers.Accept.ToString();
            return accept.Contains("application/json", StringComparison.OrdinalIgnoreCase)
                || accept.Contains("application/problem+json", StringComparison.OrdinalIgnoreCase)
                || string.Equals(request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);
        }
    }
}
