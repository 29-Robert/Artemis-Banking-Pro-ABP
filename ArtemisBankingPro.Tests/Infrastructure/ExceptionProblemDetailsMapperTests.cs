using ArtemisBankingPro.Application.Exceptions;
using ArtemisBankingPro.Infrastructure.ErrorHandling;
using ArtemisBankingPro.Infrastructure.Logging;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using Xunit;

namespace ArtemisBankingPro.Tests.Infrastructure
{
    public class ExceptionProblemDetailsMapperTests
    {
        public static IEnumerable<object[]> Cases => new List<object[]>
        {
            new object[] { new BusinessException("x"), 400 },
            new object[] { new ConflictException("x"), 409 },
            new object[] { new ForbiddenAccessException("x"), 403 },
            new object[] { new UnauthorizedAccessException("x"), 401 },
            new object[] { new KeyNotFoundException("x"), 404 },
            new object[] { new ArgumentException("x"), 400 },
            new object[] { new InvalidOperationException("x"), 400 },
            new object[] { new Exception("x"), 500 },
        };

        [Theory]
        [MemberData(nameof(Cases))]
        public void Map_ReturnsExpectedStatus(Exception exception, int expectedStatus)
        {
            Assert.Equal(expectedStatus, ExceptionProblemDetailsMapper.Map(exception).Status);
        }

        [Fact]
        public void Map_UnexpectedException_DoesNotExposeInternalMessage()
        {
            var problem = ExceptionProblemDetailsMapper.Map(new Exception("Cadena de conexión: Server=secreto"));

            Assert.DoesNotContain("secreto", problem.Detail);
        }

        [Fact]
        public void Map_ValidationException_IncludesErrorsPerField()
        {
            var exception = new ValidationException(new[]
            {
                new ValidationFailure("Email", "Correo inválido."),
                new ValidationFailure("Email", "El correo es requerido."),
                new ValidationFailure("Cedula", "Cédula inválida.")
            });

            var problem = ExceptionProblemDetailsMapper.Map(exception);

            Assert.Equal(400, problem.Status);
            var errors = Assert.IsType<Dictionary<string, string[]>>(problem.Extensions["errors"]);
            Assert.Equal(2, errors["Email"].Length);
            Assert.Single(errors["Cedula"]);
        }

        [Fact]
        public void Enrich_UsesCorrelationIdFromRequest()
        {
            var context = new DefaultHttpContext();
            context.Request.Path = "/api/users";
            context.Items[RequestLogContextMiddleware.CorrelationItemKey] = "corr-123";

            var problem = ExceptionProblemDetailsMapper.Enrich(ExceptionProblemDetailsMapper.FromStatusCode(404), context);

            Assert.Equal("corr-123", problem.Extensions["traceId"]);
            Assert.Equal("/api/users", problem.Instance);
            Assert.Equal(404, problem.Status);
        }
    }
}
