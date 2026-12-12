using System.Diagnostics;
using System.Text.Json;
using Aguacates.Application.Common;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;

namespace Aguacates.Api.Middleware;

/// <summary>
/// Translates exceptions to the contract's error bodies (D-14). Unlike the CreacionItems middleware,
/// it never returns exception messages of unexpected errors: they may carry SQL, paths or personal data.
/// </summary>
public sealed class ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger, IOptions<JsonOptions> json)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (ValidacionException ex)
        {
            await EscribirAsync(context, StatusCodes.Status400BadRequest, new ErrorResponse(ex.Errores));
        }
        catch (BadHttpRequestException ex)
        {
            var campo = (ex.InnerException as JsonException)?.Path is { Length: > 2 } path ? path[2..] : "cuerpo";
            await EscribirAsync(context, StatusCodes.Status400BadRequest,
                new ErrorResponse([new CampoError(campo, "Valor con formato inválido.")]));
        }
        catch (NoEncontradoException ex)
        {
            await EscribirAsync(context, StatusCodes.Status404NotFound, new ErrorResponse([new CampoError(ex.Campo, ex.Message)]));
        }
        catch (ConflictoIdempotenciaException ex)
        {
            await EscribirAsync(context, StatusCodes.Status409Conflict, new ErrorResponse([new CampoError("Idempotency-Key", ex.Message)]));
        }
        catch (Exception ex)
        {
            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
            logger.LogError(ex, "Unhandled error. TraceId {TraceId}", traceId);
            await EscribirAsync(context, StatusCodes.Status500InternalServerError,
                new { mensaje = "Ocurrió un error inesperado. Informe este código a soporte.", trace_id = traceId });
        }
    }

    private Task EscribirAsync<T>(HttpContext context, int status, T body)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(body, json.Value.SerializerOptions);
    }
}
