using Aniversarios.Domain.Comum;

namespace Aniversarios.Application.Comum;

/// <summary>
/// Converte o gênero da requisição (string, ex.: "Feminino") para a enum do domínio.
/// Rejeita texto inválido e numéricos fora da enumeração (RN-12) com erro por campo.
/// </summary>
public static class ConversorDeGenero
{
    public static Genero Converter(string? valor)
    {
        if (Enum.TryParse<Genero>(valor, ignoreCase: true, out var genero)
            && Enum.IsDefined(genero))
        {
            return genero;
        }

        throw new ErroValidacaoException(new Dictionary<string, string[]>
        {
            ["genero"] = ["Gênero inválido."],
        });
    }
}
