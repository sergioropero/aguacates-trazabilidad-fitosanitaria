using Aguacates.Application.Common;
using Aguacates.Domain.Catalogo;

namespace Aguacates.Infrastructure.Catalogo;

/// <summary>Product catalog kept by the agronomist, loaded from configuration (appsettings "Catalogo").</summary>
public sealed class CatalogoProductos(IEnumerable<Producto> productos) : ICatalogoProductos
{
    private readonly Dictionary<string, Producto> _porCodigo = productos.ToDictionary(p => p.Codigo, StringComparer.Ordinal);

    public Producto? Buscar(string codigo) => _porCodigo.GetValueOrDefault(codigo);

    public IReadOnlyCollection<Producto> Todos => _porCodigo.Values;
}
