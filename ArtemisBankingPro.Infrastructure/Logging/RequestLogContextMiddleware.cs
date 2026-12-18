using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace ArtemisBankingPro.Infrastructure.Logging
{
    /// <summary>
    /// Agrega a cada log de la solicitud: identificador de correlación, usuario autenticado,
    /// rol y endpoint. Serilog los toma con Enrich.FromLogContext().
    /// Debe registrarse después de UseAuthentication para conocer al usuario.
    /// </summary>
    public class RequestLogContextMiddleware
    {
        public const string CorrelationHeader = "X-Correlation-ID";
        public const string CorrelationItemKey = "CorrelationId";

        private readonly RequestDelegate _next;
        private readonly ILogger<RequestLogContextMiddleware> _logger;

        public RequestLogContextMiddleware(RequestDelegate next, ILogger<RequestLogContextMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            // Se reutiliza el id que envíe el cliente; si no hay, se usa el TraceIdentifier de la solicitud.
            var correlationId = context.Request.Headers.TryGetValue(CorrelationHeader, out var header) && !string.IsNullOrWhiteSpace(header)
                ? header.ToString()
                : context.TraceIdentifier;
            context.Items[CorrelationItemKey] = correlationId;

            context.Response.OnStarting(() =>
            {
                context.Response.Headers[CorrelationHeader] = correlationId;
                return Task.CompletedTask;
            });

            var user = context.User;
            var isAuthenticated = user?.Identity?.IsAuthenticated == true;

            // Solo el nombre de usuario y el rol: nunca tokens, contraseñas ni otros datos sensibles.
            var scope = new Dictionary<string, object?>
            {
                ["CorrelationId"] = correlationId,
                ["UserName"] = isAuthenticated
                    ? user!.FindFirst(ClaimTypes.Name)?.Value ?? user.FindFirst("unique_name")?.Value ?? user.Identity!.Name
                    : "anónimo",
                ["Role"] = isAuthenticated ? user!.FindFirst(ClaimTypes.Role)?.Value ?? "sin rol" : "sin rol",
                ["Endpoint"] = $"{context.Request.Method} {context.Request.Path}"
            };

            using (_logger.BeginScope(scope))
            {
                await _next(context);
            }
        }
    }

    public static class RequestLogContextExtensions
    {
        public static IApplicationBuilder UseRequestLogContext(this IApplicationBuilder app)
            => app.UseMiddleware<RequestLogContextMiddleware>();
    }
}
