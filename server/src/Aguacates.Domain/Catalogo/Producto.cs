namespace Aguacates.Domain.Catalogo;

/// <summary>Phytosanitary product from the agronomist's catalog (configuration, not an entity).</summary>
public sealed record Producto(
    string Codigo,
    string Nombre,
    string Unidad,
    decimal DosisMaximaPorHa,
    int CarenciaDias,
    int ReingresoHoras);
