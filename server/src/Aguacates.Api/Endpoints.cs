using Aguacates.Api.Seguridad;
using Aguacates.Application.Aplicaciones;
using Aguacates.Application.Lotes;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Aguacates.Api;

/// <summary>Cuerpo del POST /aplicaciones (snake_case según el contrato).</summary>
public sealed record RegistrarAplicacionRequest(
    string? Lote, string? Producto, decimal? Cantidad, string? CedulaAplicador, string? FechaHoraFin);

public static class Endpoints
{
    public const string PoliticaRegistro = "RegistrarAplicacion";

    public static void MapEndpoints(this WebApplication app)
    {
        var v1 = app.MapGroup("/api/v1").RequireAuthorization();

        v1.MapPost("/aplicaciones", async (
                RegistrarAplicacionRequest body,
                [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
                ISender sender,
                CancellationToken ct) =>
            {
                var dto = await sender.Send(new RegistrarAplicacionCommand(
                    body.Lote, body.Producto, body.Cantidad, body.CedulaAplicador, body.FechaHoraFin, idempotencyKey), ct);
                return Results.Json(dto, statusCode: StatusCodes.Status201Created);
            })
            .RequireAuthorization(PoliticaRegistro);

        v1.MapGet("/lotes", async (string? estado, int? pagina, int? tamano, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new ConsultarLotesQuery(estado, pagina ?? 1, tamano ?? ConsultarLotesQuery.TamanoMaximo), ct)));
    }
}
