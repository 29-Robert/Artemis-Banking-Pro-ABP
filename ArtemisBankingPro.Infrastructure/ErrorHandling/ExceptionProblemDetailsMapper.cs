using System;
using System.Collections.Generic;
using System.Linq;
using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Infrastructure.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace ArtemisBankingPro.Infrastructure.ErrorHandling
{
    /// <summary>
    /// Traduce excepciones a respuestas Problem Details (RFC 7807).
    /// Lo usan los Global Exception Handlers de la API y de la WebApp, para que ambas respondan igual.
    /// </summary>
    public static class ExceptionProblemDetailsMapper
    {
        public const string ProblemDetailsItemKey = "ProblemDetails";

        public static ProblemDetails Map(Exception exception)
        {
            return exception switch
            {
                UnauthorizedAccessException => Create(StatusCodes.Status401Unauthorized, "No autorizado", exception.Message),
                ForbiddenAccessException => Create(StatusCodes.Status403Forbidden, "Acceso denegado", exception.Message),
                ConflictException => Create(StatusCodes.Status409Conflict, "Conflicto", exception.Message),
                BusinessException => Create(StatusCodes.Status400BadRequest, "Error de negocio", exception.Message),
                KeyNotFoundException => Create(StatusCodes.Status404NotFound, "Recurso no encontrado", exception.Message),
                FluentValidation.ValidationException validationEx => CreateValidation(validationEx),
                HighRiskClientException highRiskEx => CreateHighRisk(highRiskEx),
                InvalidOperationException => Create(StatusCodes.Status400BadRequest, "Error de negocio", exception.Message),
                ArgumentException => Create(StatusCodes.Status400BadRequest, "Parámetros inválidos", exception.Message),
                // Errores no previstos: nunca se expone el mensaje interno al cliente.
                _ => Create(StatusCodes.Status500InternalServerError, "Error interno del servidor",
                    "Ha ocurrido un error inesperado. Intente nuevamente más tarde.")
            };
        }

        /// <summary>Problem Details para un código de estado sin excepción (404, 403, etc.).</summary>
        public static ProblemDetails FromStatusCode(int statusCode)
        {
            return statusCode switch
            {
                StatusCodes.Status400BadRequest => Create(statusCode, "Solicitud inválida", "La solicitud no es válida."),
                StatusCodes.Status401Unauthorized => Create(statusCode, "No autorizado", "No tiene autorización para acceder a este recurso."),
                StatusCodes.Status403Forbidden => Create(statusCode, "Acceso denegado", "Acceso denegado. No tiene permisos para utilizar este recurso."),
                StatusCodes.Status404NotFound => Create(statusCode, "Recurso no encontrado", "La página o el recurso solicitado no existe."),
                >= 500 => Create(statusCode, "Error interno del servidor", "Ha ocurrido un error inesperado. Intente nuevamente más tarde."),
                _ => Create(statusCode, "Error", "No fue posible procesar la solicitud.")
            };
        }

        /// <summary>Agrega el tipo, la ruta y el identificador de correlación de la solicitud.</summary>
        public static ProblemDetails Enrich(ProblemDetails problemDetails, HttpContext httpContext, string? instance = null)
        {
            problemDetails.Type ??= "https://tools.ietf.org/html/rfc7807";
            problemDetails.Instance ??= instance ?? httpContext.Request.Path;
            problemDetails.Extensions["traceId"] = GetCorrelationId(httpContext);
            return problemDetails;
        }

        public static string GetCorrelationId(HttpContext httpContext)
        {
            return httpContext.Items[RequestLogContextMiddleware.CorrelationItemKey] as string ?? httpContext.TraceIdentifier;
        }

        /// <summary>
        /// Registra la excepción con los datos de la solicitud. Los handlers corren fuera del scope de
        /// RequestLogContextMiddleware, por eso usuario, rol y correlación se agregan aquí.
        /// Errores 5xx: Error; errores del cliente (4xx): Warning.
        /// </summary>
        public static void Log(ILogger logger, Exception exception, ProblemDetails problemDetails, HttpContext httpContext, string? path = null)
        {
            var user = httpContext.User?.Identity?.IsAuthenticated == true ? httpContext.User.Identity!.Name : "anónimo";
            var role = httpContext.User?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            var level = problemDetails.Status >= 500 ? LogLevel.Error : LogLevel.Warning;

            logger.Log(
                level,
                exception,
                "Error en {Method} {Path} -> {StatusCode}. Usuario: {User} ({UserRole}). Correlación: {CorrelationId}. Mensaje: {Message}",
                httpContext.Request.Method, path ?? httpContext.Request.Path.ToString(), problemDetails.Status, user, role,
                GetCorrelationId(httpContext), exception.Message);
        }

        private static ProblemDetails Create(int status, string title, string detail)
            => new() { Status = status, Title = title, Detail = detail };

        private static ProblemDetails CreateValidation(FluentValidation.ValidationException exception)
        {
            var problem = Create(StatusCodes.Status400BadRequest, "Error de validación",
                string.Join("; ", exception.Errors.Select(e => e.ErrorMessage).Distinct()));

            // Errores por campo, como en ValidationProblemDetails.
            problem.Extensions["errors"] = exception.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());
            return problem;
        }

        private static ProblemDetails CreateHighRisk(HighRiskClientException exception)
        {
            var problem = Create(StatusCodes.Status409Conflict, "Cliente de alto riesgo", exception.Message);
            problem.Extensions["riskType"] = exception.RiskType;
            problem.Extensions["currentDebt"] = exception.CurrentDebt;
            problem.Extensions["projectedDebt"] = exception.ProjectedDebt;
            problem.Extensions["averageDebt"] = exception.AverageDebt;
            return problem;
        }
    }
}
