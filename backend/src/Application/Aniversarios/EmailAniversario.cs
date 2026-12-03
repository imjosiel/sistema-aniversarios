using System.Net;
using Aniversarios.Application.Email;
using Aniversarios.Domain.Entidades;

namespace Aniversarios.Application.Aniversarios;

/// <summary>
/// Monta o e-mail de parabéns (desafio §5.3): remetente configurável, assunto
/// personalizado com o nome, corpo HTML + versão em texto simples, nome e idade
/// que o usuário está completando. Conteúdo SEMPRE escapado no HTML (SECURITY.md §7).
/// </summary>
public static class EmailAniversario
{
    public static EmailMensagem Montar(Usuario usuario, int idadeCompletando, DateOnly dataReferencia,
        string remetente, string nomeRemetente)
    {
        var nome = usuario.NomeCompleto;
        var nomeEscapado = WebUtility.HtmlEncode(nome);

        var assunto = $"Feliz aniversário, {nome}!";
        var corpoHtml =
            $"""
            <html>
              <body style="font-family: Arial, sans-serif;">
                <h1>Feliz aniversário, {nomeEscapado}! 🎉</h1>
                <p>Hoje, {dataReferencia:dd/MM/yyyy}, você completa <strong>{idadeCompletando}</strong> anos.</p>
                <p>Toda a equipe deseja um excelente dia!</p>
              </body>
            </html>
            """;
        var corpoTexto =
            $"Feliz aniversário, {nome}! Hoje, {dataReferencia:dd/MM/yyyy}, você completa {idadeCompletando} anos. Toda a equipe deseja um excelente dia!";

        return new EmailMensagem(remetente, nomeRemetente, usuario.Email, nome, assunto, corpoHtml, corpoTexto);
    }

    /// <summary>Idade que o usuário completa no ANO da notificação (não a idade exata do dia).</summary>
    public static int IdadeCompletandoNoAno(DateOnly nascimento, int ano) => ano - nascimento.Year;
}
