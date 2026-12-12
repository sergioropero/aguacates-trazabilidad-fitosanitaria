using Aguacates.Application.Common;
using Aguacates.Domain.Catalogo;
using Aguacates.Infrastructure.Catalogo;
using Aguacates.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aguacates.Infrastructure;

public static class DependencyInjection
{
    /// <summary>SQLite en local (D-02). En TEST/PRD: cambiar a UseSqlServer y su cadena de conexión.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString, IEnumerable<Producto> catalogo)
    {
        services.AddDbContext<AppDbContext>(o => o.UseSqlite(connectionString));
        services.AddScoped<ILoteRepository, LoteRepository>();
        services.AddScoped<IAplicacionRepository, AplicacionRepository>();
        services.AddSingleton<ICatalogoProductos>(new CatalogoProductos(catalogo));
        return services;
    }
}
