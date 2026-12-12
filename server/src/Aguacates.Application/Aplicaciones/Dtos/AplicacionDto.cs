using Aguacates.Application.Lotes.Dtos;

namespace Aguacates.Application.Aplicaciones.Dtos;

public sealed record ProductoDto(string Codigo, string Nombre, string Unidad);

public sealed record AplicadorDto(string CedulaEnmascarada);

/// <summary>Aplicacion del contrato, con la cédula enmascarada y el estado actualizado del lote.</summary>
public sealed record AplicacionDto(
    string Id,
    string Lote,
    ProductoDto Producto,
    decimal Cantidad,
    decimal DosisPorHa,
    AplicadorDto Aplicador,
    DateTimeOffset FechaHoraFin,
    DateTimeOffset FechaHoraRegistro,
    EstadoLoteDto EstadoLote)
{
    /// <summary>Ley 1581: la cédula nunca sale de la API sin enmascarar.</summary>
    public static string Enmascarar(string cedula) => "XXXX" + cedula[^4..];
}
