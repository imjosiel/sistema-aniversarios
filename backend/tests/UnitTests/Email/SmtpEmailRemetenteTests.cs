using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Aniversarios.Application.Email;
using Aniversarios.Infrastructure.Email;
using Microsoft.Extensions.Options;
using Xunit;

namespace Aniversarios.UnitTests.Email;

/// <summary>
/// TDD item 3 — lease de 2 min vs. SMTP lento: timeout explícito no SmtpClient
/// (default 60s, menor que o lease), para o envio lento virar falha transitória
/// (exceção absorvida pelo retry/backoff do consumer) em vez de travar o
/// consumer até o lease expirar.
///
/// Servidor "buraco negro": aceita o TCP e nunca envia o greeting 220 — o
/// cliente fica esperando a saudação, fase coberta pelo Timeout do MailKit.
/// Com o default do MailKit (120s = o lease) este teste demoraria 120s; com o
/// timeout configurado (2s) falha em segundos.
/// </summary>
public sealed class SmtpEmailRemetenteTests : IAsyncDisposable
{
    private readonly TcpListener _ouvinte = new(IPAddress.Loopback, 0);
    private readonly List<Socket> _conexoesAceitas = [];
    private Task? _aceitando;

    [Fact]
    public async Task Enviar_ServidorQueNuncaResponde_TimeoutConfigurado_FalhaEmSegundosENaoTrava()
    {
        _ouvinte.Start();
        _aceitando = AceitarESegurarAsync();
        var porta = ((IPEndPoint)_ouvinte.LocalEndpoint).Port;

        var remetente = new SmtpEmailRemetente(Options.Create(new SmtpOpcoes
        {
            Host = "127.0.0.1",
            Port = porta,
            TimeoutSegundos = 2,
        }));
        var mensagem = new EmailMensagem(
            "nao-responder@exemplo.local", "Sistema",
            "ana@example.com", "Ana",
            "Feliz aniversário, Ana!", "<p>Parabéns!</p>", "Parabéns!");

        // Teto de segurança do teste (30s): se o timeout não for aplicado e o
        // token for respeitado, o teste falha por aqui em vez de travar o CI.
        using var teto = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var relogio = Stopwatch.StartNew();
        var excecao = await Assert.ThrowsAnyAsync<Exception>(
            () => remetente.EnviarAsync(mensagem, teto.Token));
        relogio.Stop();

        // Falhou pelo timeout do SMTP, não pelo teto do teste.
        Assert.IsNotType<OperationCanceledException>(excecao);
        Assert.True(relogio.Elapsed < TimeSpan.FromSeconds(20),
            $"EnviarAsync demorou {relogio.Elapsed} — o timeout de 2s não foi aplicado.");
    }

    /// <summary>Aceita conexões e as segura abertas sem enviar nada (nem greeting).</summary>
    private async Task AceitarESegurarAsync()
    {
        try
        {
            while (true)
            {
                var socket = await _ouvinte.AcceptSocketAsync();
                _conexoesAceitas.Add(socket);
            }
        }
        catch (ObjectDisposedException)
        {
            // Ouvinte parado no Dispose — fim do teste.
        }
        catch (SocketException)
        {
            // Ouvinte parado no Dispose — fim do teste.
        }
    }

    public async ValueTask DisposeAsync()
    {
        _ouvinte.Stop();
        if (_aceitando is not null)
            await _aceitando;
        foreach (var socket in _conexoesAceitas)
            socket.Dispose();
    }
}
