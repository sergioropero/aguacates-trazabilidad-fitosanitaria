using System.Net.Http.Headers;
using Aguacates.Api.Seguridad;
using Aguacates.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Aguacates.Tests.Soporte;

/// <summary>API real por HTTP (servidor en memoria) con su propio archivo SQLite y un reloj fijo.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    /// <summary>Momento de consulta exigido por el enunciado: 2026-11-19 05:30 hora de Colombia.</summary>
    public static readonly DateTimeOffset Consulta = DateTimeOffset.Parse("2026-11-19T05:30:00-05:00");

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"aguacates-test-{Guid.NewGuid():N}.db");

    public static ApiFactory En(DateTimeOffset ahora) => new() { Reloj = new FakeTimeProvider(ahora) };

    public FakeTimeProvider Reloj { get; private init; } = new(Consulta);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Aguacates", $"Data Source={_dbPath}");
        builder.ConfigureServices(s =>
        {
            s.AddSingleton<TimeProvider>(Reloj);
        });
    }

    public HttpClient Cliente(string rol, string finca = "LE")
    {
        var auth = Services.GetRequiredService<IConfiguration>().GetSection("Auth").Get<AuthOptions>()!;
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TokensDesarrollo.Emitir(auth, $"user.{rol}", rol, finca, TimeSpan.FromHours(1)));
        return client;
    }

    public HttpClient Jefe(string finca = "LE") => Cliente(Roles.JefeAplicacion, finca);
    public HttpClient Coordinador(string finca = "LE") => Cliente(Roles.CoordinadorCosecha, finca);

    public async Task ConDbAsync(Func<AppDbContext, Task> accion)
    {
        using var scope = Services.CreateScope();
        await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
            try { File.Delete(f); } catch (IOException) { }
    }
}
