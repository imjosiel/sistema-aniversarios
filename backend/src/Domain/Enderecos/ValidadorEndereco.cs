using System.Text.RegularExpressions;
using Aniversarios.Domain.Comum;

namespace Aniversarios.Domain.Enderecos;

/// <summary>
/// Regras de validação do endereço (enunciado §3.1; RN-14).
/// CEP é gravado SEM máscara: <see cref="NormalizarCep"/> extrai apenas dígitos.
/// A lista de UFs válidas é fechada (27 unidades federativas).
/// </summary>
public static partial class ValidadorEndereco
{
    public const int DigitosCep = 8;

    [GeneratedRegex(@"^\d{8}$")]
    private static partial Regex RegexCep();

    [GeneratedRegex(@"^\d+$")]
    private static partial Regex RegexNumero();

    public static readonly string[] UfsValidas =
    [
        "AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO", "MA",
        "MT", "MS", "MG", "PA", "PB", "PR", "PE", "PI", "RJ", "RN",
        "RS", "RO", "RR", "SC", "SP", "SE", "TO",
    ];

    public static string NormalizarCep(string cep) =>
        new((cep ?? string.Empty).Where(char.IsDigit).ToArray());

    public static void Validar(string cep, string logradouro, string numero,
        string? complemento, string bairro, string cidade, string uf)
    {
        var erros = new Dictionary<string, List<string>>();

        var cepNormalizado = NormalizarCep(cep);
        if (!RegexCep().IsMatch(cepNormalizado))
            Adicionar(erros, "cep", "O CEP deve conter 8 dígitos.");

        if (string.IsNullOrWhiteSpace(logradouro))
            Adicionar(erros, "logradouro", "O logradouro é obrigatório.");
        else if (logradouro.Trim().Length > 150)
            Adicionar(erros, "logradouro", "O logradouro deve ter até 150 caracteres.");

        if (string.IsNullOrWhiteSpace(numero))
            Adicionar(erros, "numero", "O número é obrigatório.");
        else if (!RegexNumero().IsMatch(numero.Trim()))
            Adicionar(erros, "numero", "O número deve conter somente dígitos.");

        if (!string.IsNullOrWhiteSpace(complemento) && complemento.Trim().Length > 100)
            Adicionar(erros, "complemento", "O complemento deve ter até 100 caracteres.");

        if (string.IsNullOrWhiteSpace(bairro))
            Adicionar(erros, "bairro", "O bairro é obrigatório.");
        else if (bairro.Trim().Length > 100)
            Adicionar(erros, "bairro", "O bairro deve ter até 100 caracteres.");

        if (string.IsNullOrWhiteSpace(cidade))
            Adicionar(erros, "cidade", "A cidade é obrigatória.");
        else if (cidade.Trim().Length > 100)
            Adicionar(erros, "cidade", "A cidade deve ter até 100 caracteres.");

        var ufNormalizada = (uf ?? string.Empty).Trim().ToUpperInvariant();
        if (ufNormalizada.Length != 2 || !UfsValidas.Contains(ufNormalizada))
            Adicionar(erros, "uf", "Informe uma sigla de UF válida.");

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
