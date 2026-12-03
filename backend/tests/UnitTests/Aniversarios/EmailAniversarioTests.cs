using Aniversarios.Application.Aniversarios;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Entidades;
using Xunit;

namespace Aniversarios.UnitTests.Aniversarios;

/// <summary>
/// TDD Fase 4 — desafio §5.3: remetente configurável, assunto com o nome,
/// corpo HTML + texto simples, nome e IDADE que está completando.
/// </summary>
public class EmailAniversarioTests
{
    private static Usuario CriarUsuario(string nome = "Maria", string sobrenome = "da Silva") =>
        new(nome, sobrenome, "maria@example.com", Genero.Feminino, new(1990, 2, 28), DateTime.UtcNow);

    [Fact]
    public void Assunto_ContemONomeDoUsuario()
    {
        var mensagem = EmailAniversario.Montar(CriarUsuario(), 36, new(2026, 12, 3),
            remetente: "nao-responder@exemplo.local", nomeRemetente: "Sistema de Aniversários");

        Assert.Equal("Feliz aniversário, Maria da Silva!", mensagem.Assunto);
        Assert.Equal("nao-responder@exemplo.local", mensagem.RemetenteEmail);
        Assert.Equal("Sistema de Aniversários", mensagem.RemetenteNome);
        Assert.Equal("maria@example.com", mensagem.ParaEmail);
    }

    [Fact]
    public void CorpoHtml_ContemNomeEIdade()
    {
        var mensagem = EmailAniversario.Montar(CriarUsuario(), 36, new(2026, 12, 3),
            "r@x.local", "Sistema");

        Assert.Contains("Maria da Silva", mensagem.CorpoHtml);
        Assert.Contains("36", mensagem.CorpoHtml);
        Assert.Contains("<", mensagem.CorpoHtml); // é HTML de fato
    }

    [Fact]
    public void CorpoTexto_ContemNomeEIdade()
    {
        var mensagem = EmailAniversario.Montar(CriarUsuario(), 36, new(2026, 12, 3),
            "r@x.local", "Sistema");

        Assert.Contains("Maria da Silva", mensagem.CorpoTexto);
        Assert.Contains("36", mensagem.CorpoTexto);
        Assert.DoesNotContain("<", mensagem.CorpoTexto); // versão em texto puro
    }

    [Fact]
    public void NomeComCaracteresEspeciais_EhEscapadoNoHtml()
    {
        // SECURITY.md §7: conteúdo nunca inserido sem encoding (anti-XSS no cliente de e-mail).
        var mensagem = EmailAniversario.Montar(CriarUsuario(nome: "<b>Injection</b>"), 36,
            new(2026, 12, 3), "r@x.local", "Sistema");

        Assert.DoesNotContain("<b>Injection</b>", mensagem.CorpoHtml);
        Assert.Contains("&lt;b&gt;Injection&lt;/b&gt;", mensagem.CorpoHtml);
    }
}
