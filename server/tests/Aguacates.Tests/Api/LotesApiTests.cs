using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aguacates.Domain.Aplicaciones;
using Aguacates.Domain.Catalogo;
using Aguacates.Domain.Lotes;
using Aguacates.Tests.Soporte;

namespace Aguacates.Tests.Api;

public class LotesApiTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;

    public LotesApiTests(ApiFactory api) => _api = api;

    private static async Task<JsonElement> Json(HttpResponseMessage r) =>
        JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;

    [Fact]
    public async Task Los_6_lotes_de_ejemplo_a_las_0530_tienen_el_estado_esperado()
    {
        var r = await _api.Coordinador().GetAsync("/api/v1/lotes?tamano=50");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var body = await Json(r);

        Assert.Equal(48, body.GetProperty("total").GetInt32());
        Assert.Equal("2026-11-19T05:30:00-05:00", body.GetProperty("calculado_en").GetString());
        var items = body.GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("lote").GetString()!);

        Assert.Equal("EN_CARENCIA", items["LE-01"].GetProperty("estado").GetString());
        Assert.Equal("2026-11-23T00:00:00-05:00", items["LE-01"].GetProperty("cosecha_desde").GetString());
        Assert.Equal("INS-02", items["LE-01"].GetProperty("determinante").GetProperty("producto").GetString());
        Assert.Equal("2026-11-02T15:40:00-05:00", items["LE-01"].GetProperty("determinante").GetProperty("fecha_hora_fin").GetString());
        Assert.Equal("RESTRINGIDO", items["LE-02"].GetProperty("estado").GetString());
        Assert.Equal("2026-11-19T16:00:00-05:00", items["LE-02"].GetProperty("reingreso_desde").GetString());
        Assert.Equal("HABILITADO", items["LE-03"].GetProperty("estado").GetString());
        Assert.Equal("BLOQUEADO", items["LE-04"].GetProperty("estado").GetString());
        Assert.Equal("HABILITADO", items["LE-05"].GetProperty("estado").GetString());
        Assert.Equal("FER-01", items["LE-05"].GetProperty("determinante").GetProperty("producto").GetString());
        Assert.Equal("HABILITADO", items["LE-06"].GetProperty("estado").GetString());
        Assert.Equal(JsonValueKind.Null, items["LE-06"].GetProperty("determinante").ValueKind);
        Assert.Equal(2.60m, items["LE-04"].GetProperty("area_ha").GetDecimal());
    }

    [Fact]
    public async Task Filtra_por_estado_y_el_total_es_del_filtro()
    {
        var body = await Json(await _api.Coordinador().GetAsync("/api/v1/lotes?estado=EN_CARENCIA"));
        Assert.Equal(1, body.GetProperty("total").GetInt32());
        Assert.Equal("LE-01", body.GetProperty("items")[0].GetProperty("lote").GetString());
    }

    [Fact]
    public async Task Pagina_los_resultados()
    {
        var body = await Json(await _api.Coordinador().GetAsync("/api/v1/lotes?pagina=5&tamano=10"));
        Assert.Equal(8, body.GetProperty("items").GetArrayLength());
        Assert.Equal(48, body.GetProperty("total").GetInt32());
        Assert.Equal(5, body.GetProperty("pagina").GetInt32());
        Assert.Equal("LE-41", body.GetProperty("items")[0].GetProperty("lote").GetString());
    }

    [Theory]
    [InlineData("tamano=51", "tamano")]
    [InlineData("pagina=0", "pagina")]
    [InlineData("estado=COSECHABLE", "estado")]
    public async Task Parametros_invalidos_devuelven_400_con_el_campo(string query, string campo)
    {
        var r = await _api.Coordinador().GetAsync($"/api/v1/lotes?{query}");
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(campo, (await Json(r)).GetProperty("errores")[0].GetProperty("campo").GetString());
    }

    [Fact]
    public async Task Sin_token_devuelve_401()
    {
        var r = await _api.CreateClient().GetAsync("/api/v1/lotes");
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Fact]
    public async Task Cada_usuario_ve_solo_su_finca()
    {
        var body = await Json(await _api.Coordinador(finca: "LP").GetAsync("/api/v1/lotes"));
        Assert.Equal(0, body.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Respuestas_no_quedan_en_cache()
    {
        var r = await _api.Coordinador().GetAsync("/api/v1/lotes");
        Assert.Contains("no-store", r.Headers.CacheControl!.ToString());
    }
}

/// <summary>Regresión del incidente de la v1: una aplicación antigua cuenta sin importar cuántas vinieron después.</summary>
public class IncidenteLE09Tests
{
    [Fact]
    public async Task Acaricida_fuera_de_las_ultimas_500_aplicaciones_mantiene_LE09_en_carencia()
    {
        using var api = ApiFactory.En(DateTimeOffset.Parse("2026-11-13T05:18:40-05:00"));
        var client = api.Coordinador();
        await client.GetAsync("/api/v1/lotes"); // fuerza el arranque y la carga de datos iniciales

        await api.ConDbAsync(async db =>
        {
            var ab18 = new Producto("INS-02", "Acaricida AB-18", "L", 0.6m, 21, 12);
            var fun01 = new Producto("FUN-01", "Fungicida cúprico CX-50", "kg", 3.0m, 0, 24);
            var le09 = new Lote("LE-09", "LE", 4.10m);
            var le10 = new Lote("LE-10", "LE", 4.10m);
            var fin = DateTimeOffset.Parse("2026-10-30T20:15:00Z");
            db.Aplicaciones.Add(Aplicacion.Registrar(le09, ab18, 2.0m, "93412877", fin, fin.AddMinutes(17), "test"));
            // 600 aplicaciones posteriores en otro lote (más que la ventana de 500 de la v1).
            for (var i = 0; i < 600; i++)
            {
                var f = DateTimeOffset.Parse("2026-11-06T13:05:00-05:00").AddMinutes(i * 10);
                db.Aplicaciones.Add(Aplicacion.Registrar(le10, fun01, 1m, "1094556123", f, f, "test"));
            }
            await db.SaveChangesAsync();
        });

        var body = JsonDocument.Parse(await client.GetStringAsync("/api/v1/lotes?tamano=50")).RootElement;
        var le09Estado = body.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("lote").GetString() == "LE-09");
        Assert.Equal("EN_CARENCIA", le09Estado.GetProperty("estado").GetString());
        Assert.Equal("2026-11-20T00:00:00-05:00", le09Estado.GetProperty("cosecha_desde").GetString());
    }
}
