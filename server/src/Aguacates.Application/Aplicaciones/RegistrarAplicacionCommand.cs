using System.Globalization;
using System.Text.RegularExpressions;
using Aguacates.Application.Common;
using Aguacates.Application.Lotes;
using Aguacates.Domain.Aplicaciones;
using Aguacates.Domain.Fechas;
using Aguacates.Domain.Lotes;
using FluentValidation;
using MediatR;

namespace Aguacates.Application.Aplicaciones;

/// <summary>Write side (CQRS): registers an application. Fields are nullable to report every missing one.</summary>
public sealed record RegistrarAplicacionCommand(
    string? Lote,
    string? Producto,
    decimal? Cantidad,
    string? CedulaAplicador,
    string? FechaHoraFin,
    string? IdempotencyKey = null) : IRequest<AplicacionDto>
{
    /// <summary>ISO 8601 with mandatory offset: a date without zone would be read in the server's zone.</summary>
    public static bool TryParseFecha(string? valor, out DateTimeOffset fecha)
    {
        fecha = default;
        return valor is not null
            && Regex.IsMatch(valor, @"(Z|[+-]\d{2}:\d{2})$")
            && DateTimeOffset.TryParse(valor, CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha);
    }
}

public sealed class RegistrarAplicacionValidator : AbstractValidator<RegistrarAplicacionCommand>
{
    public static readonly TimeSpan AntiguedadMaxima = TimeSpan.FromHours(72);

    /// <summary>Tolerance for phone clocks slightly ahead of the server.</summary>
    public static readonly TimeSpan ToleranciaReloj = TimeSpan.FromMinutes(2);

    public RegistrarAplicacionValidator(ICatalogoProductos catalogo, TimeProvider reloj)
    {
        RuleFor(c => c.Lote).NotEmpty().OverridePropertyName("lote").WithMessage("Seleccione el lote.");

        RuleFor(c => c.Producto).NotEmpty().OverridePropertyName("producto").WithMessage("Seleccione el producto.")
            .Must(p => catalogo.Buscar(p!) is not null).When(c => !string.IsNullOrEmpty(c.Producto), ApplyConditionTo.CurrentValidator)
            .WithMessage("El producto no existe en el catálogo.");

        RuleFor(c => c.Cantidad).NotNull().OverridePropertyName("cantidad").WithMessage("Ingrese la cantidad.")
            .GreaterThan(0).WithMessage("La cantidad debe ser mayor que 0.")
            .Must(c => decimal.Round(c!.Value, 2) == c.Value).When(c => c.Cantidad is not null, ApplyConditionTo.CurrentValidator)
            .WithMessage("La cantidad admite máximo 2 decimales.");

        RuleFor(c => c.CedulaAplicador).NotEmpty().OverridePropertyName("cedula_aplicador")
            .WithMessage("Ingrese la cédula del aplicador.")
            .Matches(@"^\d{6,10}$").When(c => !string.IsNullOrEmpty(c.CedulaAplicador), ApplyConditionTo.CurrentValidator)
            .WithMessage("La cédula debe tener entre 6 y 10 dígitos.");

        RuleFor(c => c.FechaHoraFin).Cascade(CascadeMode.Stop)
            .NotEmpty().OverridePropertyName("fecha_hora_fin").WithMessage("Ingrese la fecha y hora de fin.")
            .Must(f => RegistrarAplicacionCommand.TryParseFecha(f, out _))
            .WithMessage("Fecha inválida: use ISO 8601 con zona horaria, p. ej. 2026-11-18T11:00:00-05:00.")
            .Must(f => Parse(f) <= reloj.GetUtcNow() + ToleranciaReloj)
            .WithMessage("La fecha de fin no puede ser futura.")
            .Must(f => Parse(f) >= reloj.GetUtcNow() - AntiguedadMaxima)
            .WithMessage("La fecha de fin no puede ser de hace más de 72 horas.");

        RuleFor(c => c.IdempotencyKey).MaximumLength(100).OverridePropertyName("Idempotency-Key")
            .WithMessage("La clave de idempotencia admite máximo 100 caracteres.");
    }

    private static DateTimeOffset Parse(string? f)
    {
        RegistrarAplicacionCommand.TryParseFecha(f, out var fecha);
        return fecha;
    }
}

public sealed record ProductoDto(string Codigo, string Nombre, string Unidad);

public sealed record AplicadorDto(string CedulaEnmascarada);

public sealed record AplicacionDto(
    string Id,
    string Lote,
    ProductoDto Producto,
    decimal Cantidad,
    decimal DosisPorHa,
    AplicadorDto Aplicador,
    DateTimeOffset FechaHoraFin,
    DateTimeOffset FechaHoraRegistro,
    EstadoLoteDto EstadoLote)
{
    /// <summary>Law 1581: the national ID never leaves the API unmasked.</summary>
    public static string Enmascarar(string cedula) => "XXXX" + cedula[^4..];
}

public sealed class RegistrarAplicacionHandler(
    IUsuarioActual usuario,
    ICatalogoProductos catalogo,
    ILoteRepository lotes,
    IAplicacionRepository aplicaciones,
    TimeProvider reloj) : IRequestHandler<RegistrarAplicacionCommand, AplicacionDto>
{
    public async Task<AplicacionDto> Handle(RegistrarAplicacionCommand cmd, CancellationToken ct)
    {
        // The plot must belong to the session's farm; another farm's plot is indistinguishable from a missing one.
        var lote = await lotes.ObtenerAsync(usuario.Finca, cmd.Lote!, ct)
            ?? throw new NoEncontradoException("lote", $"El lote {cmd.Lote} no existe en la finca {usuario.Finca}.");

        if (cmd.IdempotencyKey is { } key && await aplicaciones.ObtenerPorIdempotencyKeyAsync(usuario.Finca, key, ct) is { } previa)
            return await ResponderRepeticionAsync(previa, cmd, lote, ct);

        RegistrarAplicacionCommand.TryParseFecha(cmd.FechaHoraFin, out var fin);
        var aplicacion = Aplicacion.Registrar(lote, catalogo.Buscar(cmd.Producto!)!, cmd.Cantidad!.Value,
            cmd.CedulaAplicador!, fin, reloj.GetUtcNow(), usuario.Usuario, cmd.IdempotencyKey);

        if (!await aplicaciones.AgregarAsync(aplicacion, ct))
        {
            // Concurrent retry with the same key won the race: answer with the stored one.
            var ganadora = await aplicaciones.ObtenerPorIdempotencyKeyAsync(usuario.Finca, cmd.IdempotencyKey!, ct);
            return await ResponderRepeticionAsync(ganadora!, cmd, lote, ct);
        }

        return await ResponderAsync(aplicacion, lote, ct);
    }

    private async Task<AplicacionDto> ResponderRepeticionAsync(Aplicacion previa, RegistrarAplicacionCommand cmd, Lote lote, CancellationToken ct)
    {
        RegistrarAplicacionCommand.TryParseFecha(cmd.FechaHoraFin, out var fin);
        var mismoCuerpo = previa.LoteCodigo == cmd.Lote && previa.ProductoCodigo == cmd.Producto
            && previa.Cantidad == cmd.Cantidad && previa.CedulaAplicador == cmd.CedulaAplicador
            && previa.FechaHoraFinUtc == fin.UtcDateTime;
        if (!mismoCuerpo)
            throw new ConflictoIdempotenciaException("La clave de idempotencia ya se usó con otros datos.");
        return await ResponderAsync(previa, lote, ct);
    }

    private async Task<AplicacionDto> ResponderAsync(Aplicacion a, Lote lote, CancellationToken ct)
    {
        // Status is computed after the insert, so the new application is reflected immediately.
        var vigentes = await aplicaciones.ObtenerVigentesAsync(usuario.Finca, [lote.Codigo], ct);
        var estado = CalculadoraEstadoLote.Calcular(lote, vigentes[lote.Codigo].ToList(), reloj.GetUtcNow().UtcDateTime);

        return new AplicacionDto(
            a.Id.ToString(),
            a.LoteCodigo,
            new ProductoDto(a.ProductoCodigo, a.ProductoNombre, a.ProductoUnidad),
            a.Cantidad,
            decimal.Round(a.DosisPorHa, 4),
            new AplicadorDto(AplicacionDto.Enmascarar(a.CedulaAplicador)),
            HoraColombia.ALocal(a.FechaHoraFinUtc),
            HoraColombia.ALocal(a.FechaHoraRegistroUtc),
            EstadoLoteDto.Desde(estado));
    }
}
