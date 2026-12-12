using System.Text.Json;
using Aguacates.Api;
using Aguacates.Api.Middleware;
using Aguacates.Api.Seguridad;
using Aguacates.Application;
using Aguacates.Application.Common;
using Aguacates.Domain.Catalogo;
using Aguacates.Infrastructure;
using Aguacates.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var auth = builder.Configuration.GetSection("Auth").Get<AuthOptions>()
    ?? throw new InvalidOperationException("Missing Auth configuration.");

// `dotnet run -- generar-tokens`: imprime los tokens de la sesión simulada para el cliente (solo Development, D-10).
if (args.Contains("generar-tokens"))
{
    if (!builder.Environment.IsDevelopment()) throw new InvalidOperationException("Dev tokens only in Development.");
    Console.WriteLine($"VITE_TOKEN_JEFE_APLICACION={TokensDesarrollo.Emitir(auth, "jefe.le", Roles.JefeAplicacion, "LE", TimeSpan.FromHours(12))}");
    Console.WriteLine($"VITE_TOKEN_COORDINADOR_COSECHA={TokensDesarrollo.Emitir(auth, "coordinador.le", Roles.CoordinadorCosecha, "LE", TimeSpan.FromHours(12))}");
    return;
}

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower);
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = auth.Issuer,
            ValidAudience = auth.Audience,
            IssuerSigningKey = auth.Key(),
            RoleClaimType = Claims.Rol,
            NameClaimType = Claims.Usuario,
            ClockSkew = TimeSpan.FromMinutes(1),
        };
    });
builder.Services.AddAuthorizationBuilder()
    // Toda petición exige la finca en el token: cada usuario consulta solo su finca.
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireClaim(Claims.Finca).Build())
    .AddPolicy(Endpoints.PoliticaRegistro, p => p.RequireRole(Roles.JefeAplicacion).RequireClaim(Claims.Finca));

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUsuarioActual, UsuarioActual>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(
    builder.Configuration.GetConnectionString("Aguacates") ?? throw new InvalidOperationException("Missing connection string."),
    builder.Configuration.GetSection("Catalogo").Get<List<ProductoConfig>>()!.Select(p => p.ToDomain()));

var app = builder.Build();

app.Use(async (context, next) =>
{
    // Ley 1581: ninguna respuesta de la API puede quedar en caché del navegador o de proxies (D-09).
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers.Pragma = "no-cache";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    await next();
});
app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.MapEndpoints();

using (var scope = app.Services.CreateScope())
{
    await DatosIniciales.CargarAsync(
        scope.ServiceProvider.GetRequiredService<AppDbContext>(),
        scope.ServiceProvider.GetRequiredService<ICatalogoProductos>());
}

app.Run();

public sealed class ProductoConfig
{
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Unidad { get; set; } = "";
    public decimal DosisMaximaPorHa { get; set; }
    public int CarenciaDias { get; set; }
    public int ReingresoHoras { get; set; }

    public Producto ToDomain() => new(Codigo, Nombre, Unidad, DosisMaximaPorHa, CarenciaDias, ReingresoHoras);
}

public partial class Program;
