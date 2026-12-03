using System.Text.RegularExpressions;
using Aniversarios.Domain.Comum;

namespace Aniversarios.Domain.Usuarios;

/// <summary>
/// Regras de validação do usuário (enunciado §3.1; RN-11/RN-12).
/// *Porquê no Domain:* regra pura, testável sem banco/rede; o caso de uso chama
/// este validador ANTES de persistir (a constraint do banco é a última defesa).
/// Chaves de erro = nomes dos campos da API em camelCase (contrato com o frontend).
/// </summary>
public static partial class ValidadorUsuario
{
    public const int TamanhoMaximoNome = 100;
    public const int TamanhoMaximoEmail = 320;
    public const int IdadeMinimaAnos = 16;

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex RegexEmail();

    /// <param name="hojeLocal">Data de hoje em America/Sao_Paulo (RN-05) — injetada pelo caso de uso.</param>
    public static void Validar(string nome, string sobrenome, string email, Genero genero, DateOnly dataNascimento, DateOnly hojeLocal)
    {
        var erros = new Dictionary<string, List<string>>();

        if (string.IsNullOrWhiteSpace(nome))
            Adicionar(erros, "nome", "O nome é obrigatório.");
        else if (nome.Trim().Length > TamanhoMaximoNome)
            Adicionar(erros, "nome", $"O nome deve ter até {TamanhoMaximoNome} caracteres.");

        if (string.IsNullOrWhiteSpace(sobrenome))
            Adicionar(erros, "sobrenome", "O sobrenome é obrigatório.");
        else if (sobrenome.Trim().Length > TamanhoMaximoNome)
            Adicionar(erros, "sobrenome", $"O sobrenome deve ter até {TamanhoMaximoNome} caracteres.");

        var emailTrim = (email ?? string.Empty).Trim();
        if (emailTrim.Length == 0)
            Adicionar(erros, "email", "O e-mail é obrigatório.");
        else if (emailTrim.Length > TamanhoMaximoEmail)
            Adicionar(erros, "email", $"O e-mail deve ter até {TamanhoMaximoEmail} caracteres.");
        else if (!RegexEmail().IsMatch(emailTrim))
            Adicionar(erros, "email", "Informe um e-mail válido.");

        if (!Enum.IsDefined(genero))
            Adicionar(erros, "genero", "Gênero inválido.");

        if (dataNascimento > hojeLocal)
            Adicionar(erros, "dataNascimento", "A data de nascimento não pode ser no futuro.");
        else if (dataNascimento.AddYears(IdadeMinimaAnos) > hojeLocal)
            Adicionar(erros, "dataNascimento", $"O usuário precisa ter pelo menos {IdadeMinimaAnos} anos.");

        if (erros.Count > 0)
            throw new ErroValidacaoException(erros.ToDictionary(e => e.Key, e => e.Value.ToArray()));
    }

    private static void Adicionar(Dictionary<string, List<string>> erros, string campo, string mensagem)
    {
        if (!erros.TryGetValue(campo, out var lista))
            erros[campo] = lista = [];
        lista.Add(mensagem);
    }
}
