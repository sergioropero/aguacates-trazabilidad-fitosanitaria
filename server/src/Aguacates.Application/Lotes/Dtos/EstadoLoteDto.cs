using Aguacates.Domain.Fechas;
using Aguacates.Domain.Lotes;

namespace Aguacates.Application.Lotes.Dtos;

public sealed record DeterminanteDto(string Producto, DateTimeOffset FechaHoraFin);

/// <summary>EstadoLote del contrato. Las fechas salen de la API en hora de Colombia con offset explícito.</summary>
public sealed record EstadoLoteDto(
    string Lote,
    decimal AreaHa,
    string Estado,
    DateTimeOffset? ReingresoDesde,
    DateTimeOffset? CosechaDesde,
    DeterminanteDto? Determinante)
{
    public static EstadoLoteDto Desde(EstadoLote e) => new(
        e.Lote,
        e.AreaHa,
        e.Estado.ToString(),
        e.ReingresoDesdeUtc is { } r ? HoraColombia.ALocal(r) : null,
        e.CosechaDesdeUtc is { } c ? HoraColombia.ALocal(c) : null,
        e.Determinante is { } d ? new DeterminanteDto(d.ProductoCodigo, HoraColombia.ALocal(d.FechaHoraFinUtc)) : null);
}
