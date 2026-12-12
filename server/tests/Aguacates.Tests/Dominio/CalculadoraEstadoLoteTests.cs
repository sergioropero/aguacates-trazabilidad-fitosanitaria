using Aguacates.Domain.Aplicaciones;
using Aguacates.Domain.Catalogo;
using Aguacates.Domain.Lotes;

namespace Aguacates.Tests.Dominio;

/// <summary>Reglas puras: los 6 lotes de ejemplo consultados el 2026-11-19 05:30 (Colombia) y sus bordes.</summary>
public class CalculadoraEstadoLoteTests
{
    private static readonly Dictionary<string, Producto> Catalogo = new()
    {
        ["FUN-01"] = new("FUN-01", "Fungicida cúprico CX-50", "kg", 3.0m, 0, 24),
        ["FUN-02"] = new("FUN-02", "Fungicida sistémico AZ-25", "L", 0.8m, 7, 4),
        ["INS-01"] = new("INS-01", "Insecticida biológico SP-12", "L", 0.4m, 1, 4),
        ["INS-02"] = new("INS-02", "Acaricida AB-18", "L", 0.6m, 21, 12),
        ["FER-01"] = new("FER-01", "Fertilizante foliar NK-10", "L", 5.0m, 0, 0),
    };

    private static readonly Dictionary<string, Lote> Lotes = new()
    {
        ["LE-01"] = new("LE-01", "LE", 4.20m),
        ["LE-02"] = new("LE-02", "LE", 3.85m),
        ["LE-03"] = new("LE-03", "LE", 5.10m),
        ["LE-04"] = new("LE-04", "LE", 2.60m),
        ["LE-05"] = new("LE-05", "LE", 4.75m),
        ["LE-06"] = new("LE-06", "LE", 3.30m),
    };

    private static readonly (string Lote, string Producto, decimal Cantidad, string Fin)[] Datos =
    [
        ("LE-05", "INS-02", 2.80m, "2026-10-25T09:10:00-05:00"),
        ("LE-01", "INS-02", 2.40m, "2026-11-02T15:40:00-05:00"),
        ("LE-03", "FUN-02", 3.00m, "2026-11-12T07:30:00-05:00"),
        ("LE-01", "INS-01", 1.50m, "2026-11-16T10:15:00-05:00"),
        ("LE-04", "INS-01", 1.20m, "2026-11-18T11:00:00-05:00"),
        ("LE-02", "FUN-01", 10.00m, "2026-11-18T16:00:00-05:00"),
        ("LE-05", "FER-01", 18.00m, "2026-11-19T04:50:00-05:00"),
    ];

    private static AplicacionVigente Vigente(string lote, string producto, decimal cantidad, string fin)
    {
        var f = DateTimeOffset.Parse(fin);
        var a = Aplicacion.Registrar(Lotes[lote], Catalogo[producto], cantidad, "93412877", f, f, "test");
        return new AplicacionVigente(a.ProductoCodigo, a.FechaHoraFinUtc, a.ReingresoDesdeUtc, a.CosechaDesdeUtc, a.DosisExcedida);
    }

    private static EstadoLote Estado(string lote, string ahora, IEnumerable<AplicacionVigente>? extra = null)
    {
        var aplicaciones = Datos.Where(d => d.Lote == lote).Select(d => Vigente(d.Lote, d.Producto, d.Cantidad, d.Fin))
            .Concat(extra ?? []).ToList();
        return CalculadoraEstadoLote.Calcular(Lotes[lote], aplicaciones, DateTimeOffset.Parse(ahora).UtcDateTime);
    }

    private static DateTime Utc(string iso) => DateTimeOffset.Parse(iso).UtcDateTime;

    private const string Consulta = "2026-11-19T05:30:00-05:00";

    [Fact]
    public void LE01_en_carencia_por_el_acaricida_aunque_la_ultima_aplicacion_sea_otra()
    {
        var e = Estado("LE-01", Consulta);
        Assert.Equal(EstadoCosecha.EN_CARENCIA, e.Estado);
        Assert.Equal(Utc("2026-11-23T00:00:00-05:00"), e.CosechaDesdeUtc);
        Assert.Equal(Utc("2026-11-16T14:15:00-05:00"), e.ReingresoDesdeUtc);
        Assert.Equal(new Determinante("INS-02", Utc("2026-11-02T15:40:00-05:00")), e.Determinante);
    }

    [Fact]
    public void LE02_restringido_porque_el_reingreso_de_24h_manda_sobre_carencia_cero()
    {
        var e = Estado("LE-02", Consulta);
        Assert.Equal(EstadoCosecha.RESTRINGIDO, e.Estado);
        Assert.Equal(Utc("2026-11-19T16:00:00-05:00"), e.ReingresoDesdeUtc);
        Assert.Equal(Utc("2026-11-19T16:00:00-05:00"), e.CosechaDesdeUtc);
        Assert.Equal("FUN-01", e.Determinante!.ProductoCodigo);
    }

    [Fact]
    public void LE03_habilitado_porque_la_carencia_vence_a_las_0000_del_dia_de_consulta()
    {
        var e = Estado("LE-03", Consulta);
        Assert.Equal(EstadoCosecha.HABILITADO, e.Estado);
        Assert.Equal(Utc("2026-11-19T00:00:00-05:00"), e.CosechaDesdeUtc);
        Assert.Equal("FUN-02", e.Determinante!.ProductoCodigo);
    }

    [Fact]
    public void LE04_bloqueado_por_dosis_excedida()
    {
        var e = Estado("LE-04", Consulta);
        Assert.Equal(EstadoCosecha.BLOQUEADO, e.Estado);
        Assert.Equal("INS-01", e.Determinante!.ProductoCodigo);
    }

    [Fact]
    public void LE05_habilitado_y_determinado_por_el_fertilizante_reciente()
    {
        var e = Estado("LE-05", Consulta);
        Assert.Equal(EstadoCosecha.HABILITADO, e.Estado);
        Assert.Equal(Utc("2026-11-19T04:50:00-05:00"), e.CosechaDesdeUtc);
        Assert.Equal(new Determinante("FER-01", Utc("2026-11-19T04:50:00-05:00")), e.Determinante);
    }

    [Fact]
    public void LE06_sin_aplicaciones_habilitado_explicito_sin_determinante()
    {
        var e = Estado("LE-06", Consulta);
        Assert.Equal(EstadoCosecha.HABILITADO, e.Estado);
        Assert.Null(e.CosechaDesdeUtc);
        Assert.Null(e.Determinante);
    }

    [Theory]
    [InlineData("2026-11-18T23:59:59-05:00", EstadoCosecha.EN_CARENCIA)]
    [InlineData("2026-11-19T00:00:00-05:00", EstadoCosecha.HABILITADO)]
    public void Borde_de_carencia_a_medianoche_de_Colombia(string ahora, EstadoCosecha esperado) =>
        Assert.Equal(esperado, Estado("LE-03", ahora).Estado);

    [Theory]
    [InlineData("2026-11-19T15:59:59-05:00", EstadoCosecha.RESTRINGIDO)]
    [InlineData("2026-11-19T16:00:00-05:00", EstadoCosecha.HABILITADO)]
    public void Borde_de_reingreso(string ahora, EstadoCosecha esperado) =>
        Assert.Equal(esperado, Estado("LE-02", ahora).Estado);

    [Fact]
    public void Dosis_igual_a_la_maxima_no_bloquea()
    {
        // 1,04 L / 2,60 ha = 0,40 L/ha = máxima de INS-01.
        var e = CalculadoraEstadoLote.Calcular(Lotes["LE-04"],
            [Vigente("LE-04", "INS-01", 1.04m, "2026-11-18T11:00:00-05:00")], Utc(Consulta));
        Assert.Equal(EstadoCosecha.HABILITADO, e.Estado);
    }

    [Fact]
    public void Bloqueado_aunque_hayan_vencido_carencia_y_reingreso()
    {
        Assert.Equal(EstadoCosecha.BLOQUEADO, Estado("LE-04", "2026-12-31T00:00:00-05:00").Estado);
    }

    [Theory]
    // 10:00 Colombia = 15:00Z: contar días en UTC permitiría cosechar desde el 9-nov 19:00 (5 horas antes).
    [InlineData("2026-11-03T10:00:00-05:00")]
    // 21:00 Colombia = 02:00Z del día siguiente: contar en UTC lo retrasaría al 10-nov 19:00.
    [InlineData("2026-11-03T21:00:00-05:00")]
    public void Carencia_en_dias_calendario_de_Colombia_no_de_UTC(string fin)
    {
        var e = CalculadoraEstadoLote.Calcular(Lotes["LE-03"], [Vigente("LE-03", "FUN-02", 1m, fin)], Utc("2026-11-09T20:00:00-05:00"));
        Assert.Equal(Utc("2026-11-10T00:00:00-05:00"), e.CosechaDesdeUtc);
        Assert.Equal(EstadoCosecha.EN_CARENCIA, e.Estado);
    }

    [Fact]
    public void Incidente_LE09_acaricida_de_hace_14_dias_sigue_en_carencia()
    {
        // AB-18 terminó el 2026-10-30 15:15 Colombia (20:15Z): cosecha permitida desde el 2026-11-20 00:00.
        var lote = new Lote("LE-09", "LE", 4.10m);
        var a = Aplicacion.Registrar(lote, Catalogo["INS-02"], 2.0m, "93412877",
            DateTimeOffset.Parse("2026-10-30T20:15:00Z"), DateTimeOffset.Parse("2026-10-30T20:32:10Z"), "test");
        var e = CalculadoraEstadoLote.Calcular(lote,
            [new(a.ProductoCodigo, a.FechaHoraFinUtc, a.ReingresoDesdeUtc, a.CosechaDesdeUtc, a.DosisExcedida)],
            Utc("2026-11-13T05:31:44-05:00"));
        Assert.Equal(EstadoCosecha.EN_CARENCIA, e.Estado);
        Assert.Equal(Utc("2026-11-20T00:00:00-05:00"), e.CosechaDesdeUtc);
    }
}
