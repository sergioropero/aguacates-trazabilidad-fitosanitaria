using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aguacates.Tests.Soporte;
using Microsoft.EntityFrameworkCore;

namespace Aguacates.Tests.Api;

public class AplicacionesApiTests : IDisposable
{
    private readonly ApiFactory _api = new();

    public void Dispose() => _api.Dispose();

    private static object Cuerpo(string lote = "LE-06", string producto = "FUN-01", decimal cantidad = 3.30m,
        string cedula = "93412877", string fin = "2026-11-19T05:00:00-05:00") =>
        new { lote, producto, cantidad, cedula_aplicador = cedula, fecha_hora_fin = fin };

    private static async Task<JsonElement> Json(HttpResponseMessage r) =>
        JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;

    private static IEnumerable<string> Campos(JsonElement body) =>
        body.GetProperty("errores").EnumerateArray().Select(e => e.GetProperty("campo").GetString()!);

    [Fact]
    public async Task Registra_enmascara_la_cedula_y_devuelve_el_estado_actualizado_del_lote()
    {
        var r = await _api.Jefe().PostAsJsonAsync("/api/v1/aplicaciones", Cuerpo());
        var texto = await r.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.DoesNotContain("93412877", texto);
        var body = JsonDocument.Parse(texto).RootElement;
        Assert.Equal("XXXX2877", body.GetProperty("aplicador").GetProperty("cedula_enmascarada").GetString());
        Assert.Equal(1.0m, body.GetProperty("dosis_por_ha").GetDecimal());
        Assert.Equal("Fungicida cúprico CX-50", body.GetProperty("producto").GetProperty("nombre").GetString());
        Assert.Equal("2026-11-19T05:30:00-05:00", body.GetProperty("fecha_hora_registro").GetString());
        // FUN-01 tiene 24 h de reingreso: LE-06 pasa de HABILITADO a RESTRINGIDO de inmediato.
        Assert.Equal("RESTRINGIDO", body.GetProperty("estado_lote").GetProperty("estado").GetString());
        Assert.Equal("2026-11-20T05:00:00-05:00", body.GetProperty("estado_lote").GetProperty("reingreso_desde").GetString());

        var lotes = await Json(await _api.Jefe().GetAsync("/api/v1/lotes?estado=RESTRINGIDO"));
        Assert.Contains(lotes.GetProperty("items").EnumerateArray(), i => i.GetProperty("lote").GetString() == "LE-06");
    }

    [Fact]
    public async Task Dosis_excedida_se_registra_y_bloquea_el_lote()
    {
        var r = await _api.Jefe().PostAsJsonAsync("/api/v1/aplicaciones", Cuerpo(producto: "INS-01", cantidad: 2.00m));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.Equal("BLOQUEADO", (await Json(r)).GetProperty("estado_lote").GetProperty("estado").GetString());
    }

    [Theory]
    [InlineData(0, "93412877", "2026-11-19T05:00:00-05:00", "cantidad")]
    [InlineData(1.234, "93412877", "2026-11-19T05:00:00-05:00", "cantidad")]
    [InlineData(1, "12345", "2026-11-19T05:00:00-05:00", "cedula_aplicador")]
    [InlineData(1, "12345678901", "2026-11-19T05:00:00-05:00", "cedula_aplicador")]
    [InlineData(1, "93412877", "2026-11-19T05:40:00-05:00", "fecha_hora_fin")]
    [InlineData(1, "93412877", "2026-11-16T05:29:59-05:00", "fecha_hora_fin")]
    [InlineData(1, "93412877", "2026-11-19T05:00:00", "fecha_hora_fin")]
    public async Task Datos_invalidos_devuelven_400_con_el_campo_a_corregir(decimal cantidad, string cedula, string fin, string campo)
    {
        var r = await _api.Jefe().PostAsJsonAsync("/api/v1/aplicaciones", Cuerpo(cantidad: cantidad, cedula: cedula, fin: fin));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal([campo], Campos(await Json(r)));
    }

    [Theory]
    [InlineData("123456", "2026-11-16T05:30:00-05:00")] // 6 dígitos, exactamente 72 h
    [InlineData("1234567890", "2026-11-19T05:30:00-05:00")] // 10 dígitos, exactamente ahora
    public async Task Bordes_validos_se_aceptan(string cedula, string fin)
    {
        var r = await _api.Jefe().PostAsJsonAsync("/api/v1/aplicaciones", Cuerpo(cedula: cedula, fin: fin));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
    }

    [Fact]
    public async Task Reporta_todos_los_campos_faltantes()
    {
        var r = await _api.Jefe().PostAsJsonAsync("/api/v1/aplicaciones", new { });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(new[] { "cantidad", "cedula_aplicador", "fecha_hora_fin", "lote", "producto" }, Campos(await Json(r)).Order());
    }

    [Fact]
    public async Task Producto_fuera_del_catalogo_es_400()
    {
        var r = await _api.Jefe().PostAsJsonAsync("/api/v1/aplicaciones", Cuerpo(producto: "XXX-99"));
        Assert.Equal(["producto"], Campos(await Json(r)));
    }

    [Fact]
    public async Task Coordinador_no_puede_registrar()
    {
        var r = await _api.Coordinador().PostAsJsonAsync("/api/v1/aplicaciones", Cuerpo());
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Theory]
    [InlineData("LE", "LE-99")]
    [InlineData("LP", "LE-01")] // lote de otra finca
    public async Task Lote_que_no_es_de_la_finca_de_la_sesion_es_404(string finca, string lote)
    {
        var r = await _api.Jefe(finca).PostAsJsonAsync("/api/v1/aplicaciones", Cuerpo(lote: lote));
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task Reintento_con_la_misma_clave_no_duplica()
    {
        var client = _api.Jefe();
        client.DefaultRequestHeaders.Add("Idempotency-Key", "clave-1");

        var r1 = await client.PostAsJsonAsync("/api/v1/aplicaciones", Cuerpo());
        var r2 = await client.PostAsJsonAsync("/api/v1/aplicaciones", Cuerpo());

        Assert.Equal(HttpStatusCode.Created, r2.StatusCode);
        Assert.Equal((await Json(r1)).GetProperty("id").GetString(), (await Json(r2)).GetProperty("id").GetString());
        await _api.ConDbAsync(async db => Assert.Equal(1, await db.Aplicaciones.CountAsync(a => a.IdempotencyKey == "clave-1")));

        var r3 = await client.PostAsJsonAsync("/api/v1/aplicaciones", Cuerpo(cantidad: 1.00m));
        Assert.Equal(HttpStatusCode.Conflict, r3.StatusCode);
    }

    [Fact]
    public async Task Las_aplicaciones_no_se_modifican()
    {
        await _api.Jefe().GetAsync("/api/v1/lotes");
        await _api.ConDbAsync(async db =>
        {
            var a = await db.Aplicaciones.FirstAsync();
            db.Entry(a).Property(x => x.Cantidad).CurrentValue = 99m;
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        });
    }

    [Fact]
    public async Task Json_mal_formado_indica_el_campo()
    {
        var r = await _api.Jefe().PostAsync("/api/v1/aplicaciones",
            new StringContent("""{"lote":"LE-06","cantidad":"abc"}""", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(["cantidad"], Campos(await Json(r)));
    }
}
