using System.Text.Json;
using Aniversarios.Application.Aniversarios;
using Aniversarios.Application.Comum;
using Aniversarios.Domain.Comum;
using Aniversarios.Domain.Entidades;
using Aniversarios.Infrastructure.Mensageria;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using Xunit;

namespace Aniversarios.IntegrationTests.Mensageria;

/// <summary>
/// E2E do núcleo do desafio (§9): rotina → Outbox → RabbitMQ → consumer idempotente
/// → SMTP (Mailpit) — e o caminho de falha: SMTP inacessível → tentativas esgotadas
/// → Falha persistida + mensagem na DLQ. Tudo com infraestrutura REAL em containers.
/// </summary>
[Collection("fluxo-completo")]
public class FluxoCompletoTests(FluxoCompletoFixture fixture)
{
    private static readonly DateOnly HojeLocal = RelogioLocal.DataLocalDeHoje(TimeProvider.System);

    private static string EmailUnico(string prefixo) => $"{prefixo}-{Guid.NewGuid():N}@exemplo.local";

    private static DateOnly NascimentoAniversariante() => HojeLocal.AddYears(-30); // 30 anos hoje

    private async Task<long> SemearAniversarianteAsync(string email)
    {
        await using var contexto = fixture.CriarContexto();
        var usuario = new Usuario("Maria", "Silva", email, Genero.Feminino,
            NascimentoAniversariante(), DateTime.UtcNow);
        contexto.Usuarios.Add(usuario);
        await contexto.SaveChangesAsync();
        return usuario.Id;
    }

    [Fact]
    public async Task Rotina_Fila_Consumer_E_Mailpit_UmUnicoEmailPorUsuarioAno()
    {
        var email = EmailUnico("feliz");
        var usuarioId = await SemearAniversarianteAsync(email);

        var provedor = fixture.CriarProvedor();
        using var _ = provedor;
        var consumidor = ActivatorUtilities.CreateInstance<ConsumidorNotificacoes>(provedor);
        await consumidor.StartAsync(CancellationToken.None);

        try
        {
            using var escopo = provedor.CreateScope();

            // 1. Rotina identifica o aniversariante e registra notificação + Outbox (mesma transação).
            // (a fixture compartilha o banco entre testes: asserções são no MÍNIMO o meu usuário)
            var rotina = escopo.ServiceProvider.GetRequiredService<ExecutarRotinaAniversarios>();
            var resultado = await rotina.ExecutarAsync(null, CancellationToken.None);
            Assert.True(resultado.TotalAniversariantes >= 1);
            Assert.True(resultado.NovasNotificacoes >= 1);

            // 2. Publisher publica a Outbox no RabbitMQ (com confirms).
            var publicador = escopo.ServiceProvider.GetRequiredService<IOutboxPublicador>();
            Assert.Equal(1, await publicador.PublicarPendentesAsync(CancellationToken.None));

            // 3. Consumer consome, envia via SMTP e o Mailpit RECEBE o e-mail
            //    (contagem FILTRADA pelo destinatário deste teste — o banco é compartilhado).
            var (total, assunto) = await Espera.AtéAsync(
                TimeSpan.FromSeconds(30),
                async () => await ConsultarMailpitAsync(email),
                r => r.Total >= 1,
                "e-mail chegar no Mailpit");
            Assert.Contains("Maria Silva", assunto);

            // 4. Estado persistido: Enviado (ACK só depois da persistência).
            var status = await Espera.AtéAsync(
                TimeSpan.FromSeconds(15),
                async () => (await ConsultarNotificacaoAsync(usuarioId)).Status,
                s => s == StatusNotificacao.Enviado,
                "notificação ficar Enviado");

            // 5. IDEMPOTÊNCIA ponta a ponta: segunda rotina + segunda publicação
            //    NÃO geram segundo e-mail (unique usuario/ano + consumer idempotente).
            var resultado2 = await rotina.ExecutarAsync(null, CancellationToken.None);
            Assert.Equal(0, resultado2.NovasNotificacoes);
            Assert.Equal(0, await publicador.PublicarPendentesAsync(CancellationToken.None));

            await Task.Delay(TimeSpan.FromSeconds(6)); // janela para um envio duplicado, se houvesse
            var (totalFinal, _) = await ConsultarMailpitAsync(email);
            Assert.Equal(1, totalFinal);
        }
        finally
        {
            await consumidor.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task SmtpInacessivel_TentativasEsgotadas_NotificacaoFalhaEMensagemVaiParaDlq()
    {
        var email = EmailUnico("dlq");
        var usuarioId = await SemearAniversarianteAsync(email);

        var provedor = fixture.CriarProvedor(smtpInacessivel: true);
        using var _ = provedor;
        var consumidor = ActivatorUtilities.CreateInstance<ConsumidorNotificacoes>(provedor);
        await consumidor.StartAsync(CancellationToken.None);

        try
        {
            using var escopo = provedor.CreateScope();
            await escopo.ServiceProvider.GetRequiredService<ExecutarRotinaAniversarios>()
                .ExecutarAsync(null, CancellationToken.None);
            var publicadas = await escopo.ServiceProvider.GetRequiredService<IOutboxPublicador>()
                .PublicarPendentesAsync(CancellationToken.None);
            Assert.True(publicadas >= 1, $"publisher publicou {publicadas} mensagem(ns)");

            // Falha transitória até esgotar MaxTentativas=2 → notificação Falha com erro sanitizado.
            // (60s: margem para o RabbitMQ subir com disco frio no primeiro run do suite)
            var (status, erro) = await Espera.AtéAsync(
                TimeSpan.FromSeconds(60),
                async () =>
                {
                    var n = await ConsultarNotificacaoAsync(usuarioId);
                    return (n.Status, n.Erro);
                },
                r => r.Status == StatusNotificacao.Falha,
                "notificação terminar em Falha");

            Assert.False(string.IsNullOrWhiteSpace(erro));

            // A mensagem morta fica OBSERVÁVEL na DLQ (critério de aceite §5.11).
            var mensagensNaDlq = await Espera.AtéAsync(
                TimeSpan.FromSeconds(15),
                async () => await ConsultarProfundidadeFilaAsync(provedor, "notificacoes.aniversario.dlq"),
                count => count >= 1,
                "mensagem chegar à DLQ");
            Assert.True(mensagensNaDlq >= 1);
        }
        finally
        {
            await consumidor.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Reprocessar_Falha_NovaMensagemNaOutbox_EntregaUmUnicoEmail()
    {
        var email = EmailUnico("reprocesso");
        var usuarioId = await SemearAniversarianteAsync(email);

        // Uma notificação Falha com mensagem antiga JÁ publicada (equivalente à mensagem
        // que foi para DLQ). A DLQ permanece como evidência; o reprocesso cria NOVO evento.
        long notificacaoId;
        await using (var contexto = fixture.CriarContexto())
        {
            var notificacao = new NotificacaoAniversario(usuarioId, HojeLocal.Year);
            notificacao.RegistrarFalha("Falha SMTP simulada.", DateTime.UtcNow);
            contexto.NotificacoesAniversario.Add(notificacao);
            await contexto.SaveChangesAsync();
            notificacaoId = notificacao.Id;

            var eventoAntigo = new EventoNotificacaoAniversario(
                Guid.NewGuid(), notificacaoId, usuarioId, HojeLocal.Year,
                HojeLocal.ToString("yyyy-MM-dd"), DateTime.UtcNow, EventoNotificacaoAniversario.VersaoAtual);
            var mensagemAntiga = new MensagemOutbox(
                EventoNotificacaoAniversario.TipoEvento, notificacaoId,
                JsonSerializer.Serialize(eventoAntigo), DateTime.UtcNow);
            mensagemAntiga.MarcarPublicado(DateTime.UtcNow);
            contexto.Outbox.Add(mensagemAntiga);
            await contexto.SaveChangesAsync();
        }

        var provedor = fixture.CriarProvedor(); // SMTP AGORA disponível
        using var _ = provedor;
        var consumidor = ActivatorUtilities.CreateInstance<ConsumidorNotificacoes>(provedor);
        await consumidor.StartAsync(CancellationToken.None);

        try
        {
            using var escopo = provedor.CreateScope();
            var resposta = await escopo.ServiceProvider
                .GetRequiredService<ReprocessarNotificacaoAniversario>()
                .ExecutarAsync(notificacaoId, administradorId: 99, CancellationToken.None);

            Assert.NotEqual(Guid.Empty, resposta.MensagemId);
            var publicadas = await escopo.ServiceProvider.GetRequiredService<IOutboxPublicador>()
                .PublicarPendentesAsync(CancellationToken.None);
            Assert.True(publicadas >= 1);

            var (total, assunto) = await Espera.AtéAsync(
                TimeSpan.FromSeconds(30),
                async () => await ConsultarMailpitAsync(email),
                r => r.Total >= 1,
                "e-mail do reprocessamento chegar no Mailpit");
            Assert.Contains("Maria Silva", assunto);

            var final = await Espera.AtéAsync(
                TimeSpan.FromSeconds(15),
                async () =>
                {
                    await using var contexto = fixture.CriarContexto();
                    var n = await contexto.NotificacoesAniversario.AsNoTracking().SingleAsync(x => x.Id == notificacaoId);
                    return (n.Status, n.Erro, n.ReprocessadoPor, n.Tentativas);
                },
                r => r.Status == StatusNotificacao.Enviado,
                "notificação reprocessada ficar Enviado");
            Assert.Null(final.Erro);
            Assert.Equal(99, final.ReprocessadoPor);

            await Task.Delay(TimeSpan.FromSeconds(6)); // janela para duplicata
            var (totalFinal, _) = await ConsultarMailpitAsync(email);
            Assert.Equal(1, totalFinal);
        }
        finally
        {
            await consumidor.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Metricas_ComRabbitReal_ContagensEProfundidadesDisponiveis()
    {
        var provedor = fixture.CriarProvedor();
        using var _ = provedor;
        var consumidor = ActivatorUtilities.CreateInstance<ConsumidorNotificacoes>(provedor);
        await consumidor.StartAsync(CancellationToken.None); // declara a topologia idempotentemente

        try
        {
            using var escopo = provedor.CreateScope();
            var metricas = await escopo.ServiceProvider.GetRequiredService<ObterMetricas>()
                .ExecutarAsync(CancellationToken.None);

            Assert.True(metricas.GeradoEmUtc > DateTime.UtcNow.AddMinutes(-1));
            Assert.True(metricas.NotificacoesEnviadas >= 0);
            Assert.True(metricas.OutboxPendentes >= 0);
            Assert.True(metricas.FilaEnvio >= 0);
            Assert.True(metricas.FilaDlq >= 0);
        }
        finally
        {
            await consumidor.StopAsync(CancellationToken.None);
        }
    }

    /// <summary>Mensagens do Mailpit FILTRADAS pelo destinatário do teste.</summary>
    private async Task<(int Total, string PrimeiroAssunto)> ConsultarMailpitAsync(string destinatario)
    {
        using var http = new HttpClient { BaseAddress = new Uri(fixture.MailpitBaseUrl) };
        var json = await http.GetStringAsync("api/v1/messages?limit=100");
        var raiz = JsonDocument.Parse(json).RootElement;
        var minhas = raiz.GetProperty("messages").EnumerateArray()
            .Where(m => m.GetProperty("To").EnumerateArray()
                .Any(t => (t.GetProperty("Address").GetString() ?? string.Empty)
                    .Equals(destinatario, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        var assunto = minhas.Count > 0
            ? minhas[0].GetProperty("Subject").GetString() ?? string.Empty
            : string.Empty;
        return (minhas.Count, assunto);
    }

    private async Task<(StatusNotificacao Status, string? Erro)> ConsultarNotificacaoAsync(long usuarioId)
    {
        await using var contexto = fixture.CriarContexto();
        var notificacao = await contexto.NotificacoesAniversario
            .AsNoTracking()
            .FirstOrDefaultAsync(n => n.UsuarioId == usuarioId);
        return notificacao is null
            ? (StatusNotificacao.Pendente, null)
            : (notificacao.Status, notificacao.Erro);
    }

    private static async Task<long> ConsultarProfundidadeFilaAsync(ServiceProvider provedor, string fila)
    {
        var fabrica = provedor.GetRequiredService<IRabbitMqFabricaConexoes>();
        await using var conexao = await fabrica.CriarConexaoAsync(CancellationToken.None);
        await using var canal = await conexao.CreateChannelAsync(
            new CreateChannelOptions(false, false), CancellationToken.None);
        var declaracao = await canal.QueueDeclarePassiveAsync(fila);
        return declaracao.MessageCount;
    }
}
