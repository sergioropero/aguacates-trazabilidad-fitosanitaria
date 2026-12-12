using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Aguacates.Domain.Aplicaciones;
using Aguacates.Domain.Catalogo;
using Aguacates.Domain.Lotes;
using Aguacates.Tests.Soporte;
using Xunit.Abstractions;

namespace Aguacates.Tests.Rendimiento;

/// <summary>
/// Verificación no funcional (sección 6 del enunciado): GET /lotes p95 ≤ 250 ms por página con 60 lotes y
/// 40.000 aplicaciones; POST /aplicaciones p95 ≤ 300 ms con 20 solicitudes concurrentes.
/// Se mide a través del pipeline HTTP real (servidor en memoria, archivo SQLite): sin latencia de red.
/// </summary>
[Trait("Category", "Performance")]
public class RendimientoTests(ITestOutputHelper output)
{
    private const string Finca = "PF";

    private static async Task<ApiFactory> FincaGrandeAsync()
    {
        var api = new ApiFactory();
        await api.Coordinador().GetAsync("/api/v1/lotes"); // arranque + datos iniciales
        var productos = new[]
        {
            new Producto("FUN-01", "Fungicida cúprico CX-50", "kg", 3.0m, 0, 24),
            new Producto("FUN-02", "Fungicida sistémico AZ-25", "L", 0.8m, 7, 4),
            new Producto("INS-02", "Acaricida AB-18", "L", 0.6m, 21, 12),
        };
        await api.ConDbAsync(async db =>
        {
            var lotes = Enumerable.Range(1, 60).Select(i => new Lote($"{Finca}-{i:00}", Finca, 4m)).ToList();
            db.Lotes.AddRange(lotes);
            var inicio = ApiFactory.Consulta.AddDays(-600);
            for (var i = 0; i < 40_000; i++)
            {
                var fin = inicio.AddMinutes(i * 21); // ~600 días de historial, ~69 por día
                db.Aplicaciones.Add(Aplicacion.Registrar(lotes[i % 60], productos[i % 3], 1m, "1094556123", fin, fin, "perf"));
            }
            db.ChangeTracker.AutoDetectChangesEnabled = false;
            await db.SaveChangesAsync();
        });
        return api;
    }

    private static double P95(List<double> ms)
    {
        ms.Sort();
        return ms[(int)Math.Ceiling(ms.Count * 0.95) - 1];
    }

    [Fact]
    public async Task Get_lotes_p95_por_debajo_de_250ms_con_40000_aplicaciones()
    {
        using var api = await FincaGrandeAsync();
        var client = api.Coordinador(Finca);
        for (var i = 0; i < 5; i++) await client.GetAsync("/api/v1/lotes?tamano=50"); // calentamiento

        var tiempos = new List<double>();
        for (var i = 0; i < 100; i++)
        {
            var sw = Stopwatch.StartNew();
            var r = await client.GetAsync($"/api/v1/lotes?tamano=50&pagina={i % 2 + 1}");
            sw.Stop();
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            tiempos.Add(sw.Elapsed.TotalMilliseconds);
        }

        var p95 = P95(tiempos);
        output.WriteLine($"GET /lotes (60 lotes, 40.000 aplicaciones): p95={p95:F1} ms, max={tiempos.Max():F1} ms, n=100");
        Assert.True(p95 <= 250, $"p95 {p95:F1} ms > 250 ms");
    }

    [Fact]
    public async Task Post_aplicaciones_p95_por_debajo_de_300ms_con_20_concurrentes()
    {
        using var api = await FincaGrandeAsync();
        var client = api.Jefe(Finca);
        var tiempos = new List<double>();

        for (var ronda = 0; ronda < 5; ronda++)
        {
            var tareas = Enumerable.Range(0, 20).Select(async i =>
            {
                var sw = Stopwatch.StartNew();
                var r = await client.PostAsJsonAsync("/api/v1/aplicaciones", new
                {
                    lote = $"{Finca}-{i + 1:00}",
                    producto = "FUN-02",
                    cantidad = 1.5m,
                    cedula_aplicador = "93412877",
                    fecha_hora_fin = "2026-11-19T05:00:00-05:00",
                });
                sw.Stop();
                Assert.Equal(HttpStatusCode.Created, r.StatusCode);
                return sw.Elapsed.TotalMilliseconds;
            });
            var resultados = await Task.WhenAll(tareas);
            if (ronda > 0) tiempos.AddRange(resultados); // la primera ronda es de calentamiento
        }

        var p95 = P95(tiempos);
        output.WriteLine($"POST /aplicaciones (20 concurrentes): p95={p95:F1} ms, max={tiempos.Max():F1} ms, n={tiempos.Count}");
        Assert.True(p95 <= 300, $"p95 {p95:F1} ms > 300 ms");
    }
}
