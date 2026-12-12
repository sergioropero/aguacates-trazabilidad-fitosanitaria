namespace Aguacates.Domain.Catalogo;

/// <summary>Producto fitosanitario del catálogo del agrónomo (configuración, no entidad).</summary>
public sealed record Producto(
    string Codigo,
    string Nombre,
    string Unidad,
    decimal DosisMaximaPorHa,
    int CarenciaDias,
    int ReingresoHoras);
