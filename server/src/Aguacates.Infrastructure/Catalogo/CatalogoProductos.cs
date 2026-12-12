using Aguacates.Application.Common;
using Aguacates.Domain.Catalogo;

namespace Aguacates.Infrastructure.Catalogo;

/// <summary>Catálogo de productos que mantiene el agrónomo, cargado desde configuración (appsettings "Catalogo").</summary>
public sealed class CatalogoProductos(IEnumerable<Producto> productos) : ICatalogoProductos
{
    private readonly Dictionary<string, Producto> _porCodigo = productos.ToDictionary(p => p.Codigo, StringComparer.Ordinal);

    public Producto? Buscar(string codigo) => _porCodigo.GetValueOrDefault(codigo);

    public IReadOnlyCollection<Producto> Todos => _porCodigo.Values;
}
