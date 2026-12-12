namespace Aguacates.Application.Common;

/// <summary>Generic paged list, shaped exactly as the contract's GET response (D-13).</summary>
public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Pagina,
    int Tamano,
    int Total,
    DateTimeOffset CalculadoEn);

/// <summary>Contract 400 body: { "errores": [ { "campo", "mensaje" } ] }.</summary>
public sealed record ErrorResponse(IReadOnlyList<CampoError> Errores);

public sealed record CampoError(string Campo, string Mensaje);

/// <summary>Business validation failure mapped to 400 by the error middleware.</summary>
public sealed class ValidacionException(IReadOnlyList<CampoError> errores) : Exception("Validation failed.")
{
    public IReadOnlyList<CampoError> Errores { get; } = errores;
}

/// <summary>Resource not found in the user's farm, mapped to 404.</summary>
public sealed class NoEncontradoException(string campo, string mensaje) : Exception(mensaje)
{
    public string Campo { get; } = campo;
}

/// <summary>Idempotency key reused with a different body, mapped to 409.</summary>
public sealed class ConflictoIdempotenciaException(string mensaje) : Exception(mensaje);
