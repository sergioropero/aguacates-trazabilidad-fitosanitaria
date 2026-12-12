using Aguacates.Domain.Aplicaciones;
using Aguacates.Domain.Catalogo;
using Aguacates.Domain.Lotes;

namespace Aguacates.Application.Common;

/// <summary>Usuario autenticado, tomado del token de sesión (rol y finca).</summary>
public interface IUsuarioActual
{
    string Usuario { get; }
    string Finca { get; }
}

public interface ICatalogoProductos
{
    Producto? Buscar(string codigo);
}

public interface ILoteRepository
{
    Task<Lote?> ObtenerAsync(string finca, string codigo, CancellationToken ct);
    Task<IReadOnlyList<Lote>> ListarPorFincaAsync(string finca, CancellationToken ct);
}

public interface IAplicacionRepository
{
    Task<Aplicacion?> ObtenerPorIdempotencyKeyAsync(string finca, string key, CancellationToken ct);

    /// <summary>Guarda la aplicación. Devuelve false si la clave de idempotencia ya existe (reintento concurrente).</summary>
    Task<bool> AgregarAsync(Aplicacion aplicacion, CancellationToken ct);

    /// <summary>
    /// Aplicaciones que pueden afectar el estado de los lotes: por lote, las de fecha de cosecha
    /// más tardía, las de reingreso más tardío y todas las de dosis excedida. Equivale a evaluarlas todas.
    /// </summary>
    Task<ILookup<string, AplicacionVigente>> ObtenerVigentesAsync(string finca, IReadOnlyCollection<string>? lotes, CancellationToken ct);
}
