using ArtemisBankingPro.Infrastructure.Logging;
using ArtemisBankingPro.Application;
using ArtemisBankingPro.Infrastructure;
using ArtemisBankingPro.Persistence;
using ArtemisBankingPro.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext()
    // UseSerilogRequestLogging ya registra una línea por solicitud: se reduce el ruido del framework.
    .MinimumLevel.Override("Microsoft.AspNetCore", Serilog.Events.LogEventLevel.Warning)
    // GlobalExceptionHandler ya registra cada excepción con su nivel: se evita el duplicado del framework.
    .MinimumLevel.Override("Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware", Serilog.Events.LogEventLevel.Fatal)
    .WriteTo.Console()
    .WriteTo.File("Logs/artemis_log-.txt", rollingInterval: RollingInterval.Day,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] [{CorrelationId}] {UserName} ({Role}) {Endpoint} - {Message:lj}{NewLine}{Exception}"));

builder.Services.AddPersistenceLayer(builder.Configuration);
builder.Services.AddApplicationLayer();
builder.Services.AddAutoMapper(config => config.AddMaps(typeof(ArtemisBankingPro.WebApp.Mappings.WebAppMappingProfile).Assembly));
builder.Services.AddInfrastructureLayer(builder.Configuration);

// ==========================================
// CONFIGURACIÓN DE AUTENTICACIÓN (Una sola vez)
// ==========================================
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
new IdentityBuilder(typeof(User), typeof(Role), builder.Services).AddSignInManager();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(1);
});
// Cada cuánto se comprueba que la sesión siga siendo válida: si se desactiva al usuario
// o cambia su contraseña, se le saca del sistema en ese plazo como máximo.
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));

builder.Services.AddHttpClient();

builder.Services.AddControllersWithViews(options =>
    {
        // Protección CSRF global: todo POST/PUT/DELETE debe traer el token antifalsificación.
        options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute());
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ArtemisBankingPro.WebApp.Middlewares.GlobalExceptionHandler>();

var app = builder.Build();

// Manejo centralizado de errores con Problem Details (RFC 7807), en todos los entornos:
// las excepciones pasan por GlobalExceptionHandler y los códigos 4xx/5xx sin contenido
// se muestran en la misma página de error.
app.UseExceptionHandler("/Home/Error");
app.UseStatusCodePagesWithReExecute("/Home/Error/{0}");

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

// MIDDLEWARES DE SEGURIDAD
app.UseAuthentication();
app.UseRequestLogContext();
app.UseSerilogRequestLogging();
// Dentro del registro de solicitudes: así el log muestra el código real (400, 403...) y no 500.
// El de arriba queda para los errores que ocurran antes de este punto.
app.UseExceptionHandler("/Home/Error");
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");

app.Run();
