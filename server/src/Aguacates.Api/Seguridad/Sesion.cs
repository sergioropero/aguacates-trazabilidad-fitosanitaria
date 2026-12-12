using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Aguacates.Application.Common;
using Microsoft.IdentityModel.Tokens;

namespace Aguacates.Api.Seguridad;

public static class Roles
{
    public const string JefeAplicacion = "JEFE_APLICACION";
    public const string CoordinadorCosecha = "COORDINADOR_COSECHA";
}

public static class Claims
{
    public const string Rol = "role";
    public const string Finca = "finca";
    public const string Usuario = "sub";
}

public sealed class AuthOptions
{
    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
    public string SigningKey { get; set; } = "";

    public SymmetricSecurityKey Key() => new(Encoding.UTF8.GetBytes(SigningKey));
}

/// <summary>Usuario de la petición actual, tomado solo del token validado (nunca del cuerpo ni de la consulta).</summary>
public sealed class UsuarioActual(IHttpContextAccessor accessor) : IUsuarioActual
{
    private ClaimsPrincipal User => accessor.HttpContext?.User ?? throw new InvalidOperationException("No HTTP context.");

    public string Usuario => User.FindFirstValue(Claims.Usuario) ?? throw new InvalidOperationException("Token without subject.");
    public string Finca => User.FindFirstValue(Claims.Finca) ?? throw new InvalidOperationException("Token without farm.");
}

/// <summary>
/// Sesión simulada (D-10): JWT solo para desarrollo, firmados con una llave local. En TEST/PRD el emisor
/// es el proveedor de identidad corporativo (app roles + claim de finca) y esta clase no se usa.
/// </summary>
public static class TokensDesarrollo
{
    public static string Emitir(AuthOptions options, string usuario, string rol, string finca, TimeSpan vigencia)
    {
        var token = new JwtSecurityToken(
            issuer: options.Issuer,
            audience: options.Audience,
            claims: [new Claim(Claims.Usuario, usuario), new Claim(Claims.Rol, rol), new Claim(Claims.Finca, finca)],
            expires: DateTime.UtcNow.Add(vigencia),
            signingCredentials: new SigningCredentials(options.Key(), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
