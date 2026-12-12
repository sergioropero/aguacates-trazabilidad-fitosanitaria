using FluentValidation;
using MediatR;

namespace Aguacates.Application.Common;

/// <summary>Ejecuta los validadores de FluentValidation antes de cada handler de comando o consulta.</summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var errores = new List<CampoError>();
        foreach (var validator in validators)
        {
            var result = await validator.ValidateAsync(request, ct);
            errores.AddRange(result.Errors.Select(e => new CampoError(e.PropertyName, e.ErrorMessage)));
        }

        if (errores.Count > 0) throw new ValidacionException(errores);
        return await next();
    }
}
