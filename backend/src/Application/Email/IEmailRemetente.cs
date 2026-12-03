namespace Aniversarios.Application.Email;

/// <summary>Mensagem de e-mail pronta para envio (HTML + texto simples, desafio §5.3).</summary>
public sealed record EmailMensagem(
    string RemetenteEmail,
    string RemetenteNome,
    string ParaEmail,
    string ParaNome,
    string Assunto,
    string CorpoHtml,
    string CorpoTexto);

/// <summary>
/// Abstração do envio SMTP (ADR-007): casos de uso/consumer não conhecem MailKit.
/// Implementação real: MailKit contra SMTP configurável (Mailpit em desenvolvimento).
/// Falha = exceção — quem chama decide política de retry (consumer, Fase 4).
/// </summary>
public interface IEmailRemetente
{
    Task EnviarAsync(EmailMensagem mensagem, CancellationToken cancellationToken);
}
