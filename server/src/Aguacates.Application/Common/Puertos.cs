using Aguacates.Domain.Aplicaciones;
using Aguacates.Domain.Catalogo;
using Aguacates.Domain.Lotes;

namespace Aguacates.Application.Common;

/// <summary>Authenticated user taken from the session token (role and farm).</summary>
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

    /// <summary>Stores the application. Returns false when the idempotency key already exists (concurrent retry).</summary>
    Task<bool> AgregarAsync(Aplicacion aplicacion, CancellationToken ct);

    /// <summary>
    /// Applications that can affect the status of the given plots: per plot, the ones with the latest
    /// harvest date, the latest re-entry date, and every over-dose one. Equivalent to evaluating all of them.
    /// </summary>
    Task<ILookup<string, AplicacionVigente>> ObtenerVigentesAsync(string finca, IReadOnlyCollection<string>? lotes, CancellationToken ct);
}
