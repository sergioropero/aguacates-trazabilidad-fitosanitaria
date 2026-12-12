using Aguacates.Domain.Catalogo;
using Aguacates.Domain.Lotes;

namespace Aguacates.Domain.Aplicaciones;

/// <summary>
/// Aplicación fitosanitaria: un producto asperjado sobre todo un lote. Inmutable una vez registrada
/// (trazabilidad): guarda una copia de las reglas del producto vigentes al aplicarla, y las
/// fechas que impone al lote se calculan una sola vez, aquí.
/// </summary>
public class Aplicacion
{
    public Guid Id { get; private set; }
    public string LoteCodigo { get; private set; } = default!;
    public string FincaCodigo { get; private set; } = default!;
    public string ProductoCodigo { get; private set; } = default!;
    public string ProductoNombre { get; private set; } = default!;
    public string ProductoUnidad { get; private set; } = default!;
    public decimal DosisMaximaPorHa { get; private set; }
    public int CarenciaDias { get; private set; }
    public int ReingresoHoras { get; private set; }
    public decimal Cantidad { get; private set; }
    public decimal DosisPorHa { get; private set; }
    public bool DosisExcedida { get; private set; }
    public string CedulaAplicador { get; private set; } = default!;
    public DateTime FechaHoraFinUtc { get; private set; }
    public DateTime FechaHoraRegistroUtc { get; private set; }
    public DateTime ReingresoDesdeUtc { get; private set; }
    public DateTime CosechaDesdeUtc { get; private set; }
    public string? IdempotencyKey { get; private set; }
    public string RegistradaPor { get; private set; } = default!;

    private Aplicacion() { }

    public static Aplicacion Registrar(
        Lote lote,
        Producto producto,
        decimal cantidad,
        string cedulaAplicador,
        DateTimeOffset fechaHoraFin,
        DateTimeOffset fechaHoraRegistro,
        string registradaPor,
        string? idempotencyKey = null)
    {
        var finUtc = fechaHoraFin.UtcDateTime;
        var dosisPorHa = cantidad / lote.AreaHa;
        var reingresoDesde = ReglasFitosanitarias.ReingresoDesde(finUtc, producto.ReingresoHoras);

        return new Aplicacion
        {
            Id = Guid.NewGuid(),
            LoteCodigo = lote.Codigo,
            FincaCodigo = lote.FincaCodigo,
            ProductoCodigo = producto.Codigo,
            ProductoNombre = producto.Nombre,
            ProductoUnidad = producto.Unidad,
            DosisMaximaPorHa = producto.DosisMaximaPorHa,
            CarenciaDias = producto.CarenciaDias,
            ReingresoHoras = producto.ReingresoHoras,
            Cantidad = cantidad,
            DosisPorHa = dosisPorHa,
            DosisExcedida = ReglasFitosanitarias.DosisExcedida(dosisPorHa, producto.DosisMaximaPorHa),
            CedulaAplicador = cedulaAplicador,
            FechaHoraFinUtc = finUtc,
            FechaHoraRegistroUtc = fechaHoraRegistro.UtcDateTime,
            ReingresoDesdeUtc = reingresoDesde,
            CosechaDesdeUtc = ReglasFitosanitarias.CosechaDesde(finUtc, producto.CarenciaDias, reingresoDesde),
            IdempotencyKey = idempotencyKey,
            RegistradaPor = registradaPor,
        };
    }
}
