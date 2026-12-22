using ArtemisBankingPro.Domain.Enums;
using ArtemisBankingPro.Infrastructure.ErrorHandling;
using ArtemisBankingPro.WebApp.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ArtemisBankingPro.WebApp.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;

        public HomeController(ILogger<HomeController> logger)
        {
            _logger = logger;
        }

        public IActionResult Index()
        {
            if (User.IsInRole(nameof(Roles.Administrador)))
            {
                return RedirectToAction("Index", "Admin");
            }

            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        // Página de error común: la usan UseExceptionHandler (excepciones) y
        // UseStatusCodePagesWithReExecute (404, 400, etc.). Responde con Problem Details:
        // JSON para clientes que lo piden, vista HTML para la navegación normal.
        [AllowAnonymous]
        [IgnoreAntiforgeryToken]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        [Route("Home/Error/{statusCode:int?}")]
        public IActionResult Error(int? statusCode = null)
        {
            var problem = HttpContext.Items[ExceptionProblemDetailsMapper.ProblemDetailsItemKey] as ProblemDetails;

            if (problem == null)
            {
                var exceptionFeature = HttpContext.Features.Get<IExceptionHandlerPathFeature>();
                var statusFeature = HttpContext.Features.Get<IStatusCodeReExecuteFeature>();
                var code = statusCode ?? (exceptionFeature != null ? StatusCodes.Status500InternalServerError : Response.StatusCode);

                problem = ExceptionProblemDetailsMapper.FromStatusCode(code < 400 ? StatusCodes.Status500InternalServerError : code);
                ExceptionProblemDetailsMapper.Enrich(problem, HttpContext, exceptionFeature?.Path ?? statusFeature?.OriginalPath);
            }

            var status = problem.Status ?? StatusCodes.Status500InternalServerError;
            Response.StatusCode = status;

            if (Middlewares.GlobalExceptionHandler.WantsJson(Request))
            {
                return new ObjectResult(problem)
                {
                    StatusCode = status,
                    ContentTypes = { "application/problem+json" }
                };
            }

            return View(new ErrorViewModel
            {
                StatusCode = status,
                Title = problem.Title ?? "Ha ocurrido un error",
                Detail = problem.Detail ?? "No fue posible procesar la solicitud.",
                RequestId = problem.Extensions.TryGetValue("traceId", out var traceId) ? traceId?.ToString() : HttpContext.TraceIdentifier
            });
        }
    }
}