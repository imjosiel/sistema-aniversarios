using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Enderecos;
using Xunit;

namespace Aniversarios.UnitTests.Dominio;

/// <summary>
/// TDD Fase 2 — RN-14 e campos do endereço (enunciado §3.1).
/// CEP é gravado SEM máscara: a normalização (remover não-dígitos) é parte do contrato.
/// </summary>
public class ValidadorEnderecoTests
{
    private static ErroValidacaoException Agir(string cep, string numero, string uf, string? bairro = "Centro") =>
        Assert.Throws<ErroValidacaoException>(() =>
            ValidadorEndereco.Validar(cep, "Praça da Sé", numero, null, bairro!, "São Paulo", uf));

    [Fact]
    public void Cep_ComMascara_EhNormalizadoEAceito()
    {
        Assert.Equal("01001000", ValidadorEndereco.NormalizarCep("01001-000"));
        var ex = Record.Exception(() =>
            ValidadorEndereco.Validar("01001-000", "Praça da Sé", "100", null, "Sé", "São Paulo", "sp"));
        Assert.Null(ex);
    }

    [Theory]
    [InlineData("0100100")]   // 7 dígitos
    [InlineData("010010000")] // 9 dígitos
    [InlineData("abcdefgh")]
    [InlineData("")]
    public void Cep_Sem8Digitos_EhInvalido(string cep)
    {
        var ex = Agir(cep, "100", "SP");
        Assert.Contains("cep", ex.Erros.Keys);
    }

    [Theory]
    [InlineData("100a")]
    [InlineData("s/n")]
    [InlineData("")]
    [InlineData(null)]
    public void Numero_SomenteDígitos_Obrigatorio(string? numero)
    {
        var ex = Agir("01001000", numero!, "SP");
        Assert.Contains("numero", ex.Erros.Keys);
    }

    [Fact]
    public void Uf_ForcaDaLista_EhInvalida()
    {
        var ex = Agir("01001000", "100", "XX");
        Assert.Contains("uf", ex.Erros.Keys);
    }

    [Fact]
    public void Uf_Minuscula_EhAceita()
    {
        var ex = Record.Exception(() =>
            ValidadorEndereco.Validar("01001000", "Praça da Sé", "100", null, "Sé", "São Paulo", "sp"));
        Assert.Null(ex);
    }

    [Fact]
    public void Bairro_Vazio_EhInvalido()
    {
        var ex = Agir("01001000", "100", "SP", bairro: "  ");
        Assert.Contains("bairro", ex.Erros.Keys);
    }

    [Fact]
    public void EnderecoValido_NaoLanca()
    {
        var ex = Record.Exception(() =>
            ValidadorEndereco.Validar("01001-000", "Praça da Sé", "100", "Bloco B", "Sé", "São Paulo", "SP"));
        Assert.Null(ex);
    }
}
