using Aguacates.Application.Common;
using Aguacates.Domain.Fechas;
using Aguacates.Domain.Lotes;
using FluentValidation;
using MediatR;

namespace Aguacates.Application.Lotes;

/// <summary>Read side (CQRS): harvest status of the plots of the user's farm, paged and filterable.</summary>
public sealed record ConsultarLotesQuery(string? Estado, int Pagina = 1, int Tamano = ConsultarLotesQuery.TamanoMaximo)
    : IRequest<PagedResult<EstadoLoteDto>>
{
    public const int TamanoMaximo = 50;
}

public sealed class ConsultarLotesValidator : AbstractValidator<ConsultarLotesQuery>
{
    public ConsultarLotesValidator()
    {
        RuleFor(q => q.Estado)
            .Must(e => e is null || Enum.TryParse<EstadoCosecha>(e, ignoreCase: false, out _))
            .OverridePropertyName("estado")
            .WithMessage("Estado no válido. Use HABILITADO, EN_CARENCIA, RESTRINGIDO o BLOQUEADO.");
        RuleFor(q => q.Pagina).GreaterThanOrEqualTo(1)
            .OverridePropertyName("pagina").WithMessage("La página debe ser 1 o mayor.");
        RuleFor(q => q.Tamano).InclusiveBetween(1, ConsultarLotesQuery.TamanoMaximo)
            .OverridePropertyName("tamano").WithMessage($"El tamaño debe estar entre 1 y {ConsultarLotesQuery.TamanoMaximo}.");
    }
}

public sealed class ConsultarLotesHandler(
    IUsuarioActual usuario,
    ILoteRepository lotes,
    IAplicacionRepository aplicaciones,
    TimeProvider reloj) : IRequestHandler<ConsultarLotesQuery, PagedResult<EstadoLoteDto>>
{
    public async Task<PagedResult<EstadoLoteDto>> Handle(ConsultarLotesQuery query, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();

        // A farm has tens of plots: the status depends on "now", so it is computed for all of them and
        // filtered/paged in memory. The heavy part (40k applications) is reduced in the database.
        var lotesFinca = await lotes.ListarPorFincaAsync(usuario.Finca, ct);
        var vigentes = await aplicaciones.ObtenerVigentesAsync(usuario.Finca, null, ct);

        var estados = lotesFinca
            .Select(l => CalculadoraEstadoLote.Calcular(l, vigentes[l.Codigo].ToList(), ahora.UtcDateTime))
            .Where(e => query.Estado is null || e.Estado.ToString() == query.Estado)
            .ToList();

        var pagina = estados
            .Skip((query.Pagina - 1) * query.Tamano)
            .Take(query.Tamano)
            .Select(EstadoLoteDto.Desde)
            .ToList();

        return new PagedResult<EstadoLoteDto>(pagina, query.Pagina, query.Tamano, estados.Count,
            TimeZoneInfo.ConvertTime(ahora, HoraColombia.Zona));
    }
}
