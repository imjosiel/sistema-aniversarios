using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Aniversarios.Application.Auth;
using Microsoft.IdentityModel.Tokens;

namespace Aniversarios.Api.Auth;

/// <summary>Configuração JWT lida de ambiente (Jwt:*) — nenhum segredo em código.</summary>
public sealed class JwtOpcoes
{
    public const string Secao = "Jwt";

    public string Secret { get; init; } = "";
    public string Issuer { get; init; } = "";
    public string Audience { get; init; } = "";
    public int ExpiracaoMinutos { get; init; } = 60;
}

/// <summary>
/// Emissão de JWT HMAC-SHA256 (algoritmo FIXO — evita confusão de algoritmo).
/// Claims mínimas: sub (id), email, jti. Segredo com ≥32 caracteres exigido na subida.
/// </summary>
public sealed class GeradorTokenAcesso(JwtOpcoes opcoes, TimeProvider relogio) : IGeradorTokenAcesso
{
    public TokenAcesso Gerar(long administradorId, string email)
    {
        var agoraUtc = relogio.GetUtcNow().UtcDateTime;
        var expiraEmUtc = agoraUtc.AddMinutes(opcoes.ExpiracaoMinutos);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, administradorId.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, email),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };

        var credenciais = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(opcoes.Secret)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: opcoes.Issuer,
            audience: opcoes.Audience,
            claims: claims,
            notBefore: agoraUtc,
            expires: expiraEmUtc,
            signingCredentials: credenciais);

        return new(new JwtSecurityTokenHandler().WriteToken(token), expiraEmUtc);
    }
}
