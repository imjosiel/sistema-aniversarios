using Aniversarios.Application.Email;
using MailKit; // SendAsync(MimeMessage, ct) é extension method no MailKit 5 (PortingGuide)
using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Aniversarios.Infrastructure.Email;

/// <summary>
/// Remetente SMTP real (MailKit, ADR-007). Em desenvolvimento aponta para o Mailpit
/// (Smtp__Host=mailpit); produção usa SMTP configurável com credenciais por secret.
/// Falha = exceção: a política de retry é do consumer (não daqui).
///
/// Timeout (Smtp__TimeoutSegundos, default 60s): o default do MailKit é 120s —
/// exatamente o lease de processamento (Rotina__LeaseMinutos=2). Sem timeout
/// explícito, um SMTP lento travava o consumer até o lease expirar e outro
/// consumer reclamar a notificação. Com 60s o envio lento vira falha transitória
/// (TimeoutException) bem antes do lease, e o retry/backoff do consumer assume.
///
/// Cobertura do Timeout do MailKit: vale para as operações de rede APÓS o socket
/// conectar — greeting, autenticação, envio e desconexão. Limitação conhecida
/// (FAQ do MailKit): o connect TCP em si (SYN sem resposta, host inalcançável
/// na rede) NÃO é interrompido pelo Timeout, porque o Socket.Connect não o
/// respeita; nesse caso quem interrompe é o CancellationToken.
/// </summary>
public sealed class SmtpEmailRemetente(IOptions<SmtpOpcoes> opcoes) : IEmailRemetente
{
    public async Task EnviarAsync(EmailMensagem mensagem, CancellationToken cancellationToken)
    {
        var o = opcoes.Value;

        using var cliente = new SmtpClient
        {
            // Menor que o lease (2 min): envio lento falha antes de outro
            // consumer poder reclamar a notificação. Em milissegundos.
            Timeout = Math.Max(o.TimeoutSegundos, 1) * 1000,
        };
        var seguranca = o.UsarTls ? MailKit.Security.SecureSocketOptions.StartTls : MailKit.Security.SecureSocketOptions.None;
        await cliente.ConnectAsync(o.Host, o.Port, seguranca, cancellationToken);

        try
        {
            if (!string.IsNullOrWhiteSpace(o.UserName))
                await cliente.AuthenticateAsync(o.UserName, o.Password, cancellationToken);

            var mime = new MimeMessage();
            mime.From.Add(new MailboxAddress(mensagem.RemetenteNome, mensagem.RemetenteEmail));
            mime.To.Add(new MailboxAddress(mensagem.ParaNome, mensagem.ParaEmail));
            mime.Subject = mensagem.Assunto;

            mime.Body = new BodyBuilder
            {
                HtmlBody = mensagem.CorpoHtml,
                TextBody = mensagem.CorpoTexto, // versão em texto simples (desafio §5.3)
            }.ToMessageBody();

            await cliente.SendAsync(mime, cancellationToken);
        }
        finally
        {
            // A desconexão nunca pode mascarar a falha original (ex.: timeout
            // no envio): se ela falhar, o consumer precisa ver o erro do envio.
            try
            {
                await cliente.DisconnectAsync(quit: true, cancellationToken);
            }
            catch (Exception)
            {
                // Ignorado de propósito — o resultado do envio já está decidido.
            }
        }
    }
}

/// <summary>Dados de conexão SMTP (Smtp__* — OPERATIONS.md §2; credenciais por secret).</summary>
public sealed class SmtpOpcoes
{
    public const string Secao = "Smtp";
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1025;
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool UsarTls { get; set; }

    /// <summary>
    /// Timeout (segundos) das operações SMTP — greeting, autenticação, envio
    /// (Smtp__TimeoutSegundos). Default 60s: menor que o lease de 2 min, para
    /// o envio lento virar falha transitória em vez de travar o consumer.
    /// </summary>
    public int TimeoutSegundos { get; set; } = 60;
}
