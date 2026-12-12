namespace Aguacates.Domain.Lotes;

public enum EstadoCosecha
{
    HABILITADO,
    EN_CARENCIA,
    RESTRINGIDO,
    BLOQUEADO,
}

/// <summary>Minimal projection of an application needed to compute a plot status.</summary>
public sealed record AplicacionVigente(
    string ProductoCodigo,
    DateTime FechaHoraFinUtc,
    DateTime ReingresoDesdeUtc,
    DateTime CosechaDesdeUtc,
    bool DosisExcedida);

public sealed record Determinante(string ProductoCodigo, DateTime FechaHoraFinUtc);

public sealed record EstadoLote(
    string Lote,
    decimal AreaHa,
    EstadoCosecha Estado,
    DateTime? ReingresoDesdeUtc,
    DateTime? CosechaDesdeUtc,
    Determinante? Determinante);
