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
/// </summary>
public sealed class SmtpEmailRemetente(IOptions<SmtpOpcoes> opcoes) : IEmailRemetente
{
    public async Task EnviarAsync(EmailMensagem mensagem, CancellationToken cancellationToken)
    {
        var o = opcoes.Value;

        using var cliente = new SmtpClient();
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
            await cliente.DisconnectAsync(quit: true, cancellationToken);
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
}
