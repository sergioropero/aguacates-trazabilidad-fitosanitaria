namespace Aguacates.Application.Common;

/// <summary>Listado paginado genérico, con la forma exacta de la respuesta GET del contrato (D-13).</summary>
public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Pagina,
    int Tamano,
    int Total,
    DateTimeOffset CalculadoEn);

/// <summary>Cuerpo 400 del contrato: { "errores": [ { "campo", "mensaje" } ] }.</summary>
public sealed record ErrorResponse(IReadOnlyList<CampoError> Errores);

public sealed record CampoError(string Campo, string Mensaje);

/// <summary>Falla de validación; el middleware de errores la traduce a 400.</summary>
public sealed class ValidacionException(IReadOnlyList<CampoError> errores) : Exception("Validation failed.")
{
    public IReadOnlyList<CampoError> Errores { get; } = errores;
}

/// <summary>Recurso inexistente en la finca del usuario; se traduce a 404.</summary>
public sealed class NoEncontradoException(string campo, string mensaje) : Exception(mensaje)
{
    public string Campo { get; } = campo;
}

/// <summary>Clave de idempotencia reutilizada con otro cuerpo; se traduce a 409.</summary>
public sealed class ConflictoIdempotenciaException(string mensaje) : Exception(mensaje);
