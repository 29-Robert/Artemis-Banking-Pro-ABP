using ArtemisBankingPro.Infrastructure.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Moq;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Xunit;

namespace ArtemisBankingPro.Tests.Infrastructure
{
    public class RequestLogContextMiddlewareTests
    {
        private static (RequestLogContextMiddleware middleware, List<IReadOnlyDictionary<string, object?>> scopes) Create()
        {
            var scopes = new List<IReadOnlyDictionary<string, object?>>();
            var logger = new Mock<ILogger<RequestLogContextMiddleware>>();
            logger.Setup(l => l.BeginScope(It.IsAny<Dictionary<string, object?>>()))
                .Callback<Dictionary<string, object?>>(s => scopes.Add(s))
                .Returns(Mock.Of<IDisposable>());

            var middleware = new RequestLogContextMiddleware(_ => Task.CompletedTask, logger.Object);
            return (middleware, scopes);
        }

        [Fact]
        public async Task AuthenticatedRequest_ScopeHasUserRoleEndpointAndCorrelation()
        {
            var (middleware, scopes) = Create();
            var context = new DefaultHttpContext();
            context.Request.Method = "POST";
            context.Request.Path = "/api/users";
            context.Request.Headers[RequestLogContextMiddleware.CorrelationHeader] = "abc-123";
            context.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Name, "admin"),
                new Claim(ClaimTypes.Role, "Administrador")
            }, "Test"));

            await middleware.InvokeAsync(context);

            var scope = Assert.Single(scopes);
            Assert.Equal("abc-123", scope["CorrelationId"]);
            Assert.Equal("admin", scope["UserName"]);
            Assert.Equal("Administrador", scope["Role"]);
            Assert.Equal("POST /api/users", scope["Endpoint"]);
            Assert.Equal("abc-123", context.Items[RequestLogContextMiddleware.CorrelationItemKey]);
        }

        [Fact]
        public async Task AnonymousRequest_WithoutHeader_UsesTraceIdentifier()
        {
            var (middleware, scopes) = Create();
            var context = new DefaultHttpContext { TraceIdentifier = "trace-1" };

            await middleware.InvokeAsync(context);

            var scope = Assert.Single(scopes);
            Assert.Equal("trace-1", scope["CorrelationId"]);
            Assert.Equal("anónimo", scope["UserName"]);
            Assert.Equal("sin rol", scope["Role"]);
        }
    }
}
