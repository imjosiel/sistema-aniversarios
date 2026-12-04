using System.Text;
using System.Text.Json;
using Aniversarios.Application.Aniversarios;
using Aniversarios.Domain.Entidades;
using Aniversarios.Infrastructure.Mensageria;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Xunit;

namespace Aniversarios.IntegrationTests.Mensageria;

/// <summary>
/// Mensagem inválida não some sem rastro: JSON inválido e schema incompatível
/// geram registro em mensagens_mortas (ANTES do NACK → DLQ) e contam nas métricas.
/// RabbitMQ + PostgreSQL REAIS (mesma fixture do fluxo completo).
/// </summary>
[Collection("fluxo-completo")]
public class MensagensMortasTests(FluxoCompletoFixture fixture)
{
    [Fact]
    public async Task JsonInvalido_RegistraMensagemMorta_EContaNasMetricas()
    {
        var correlacao = Guid.NewGuid().ToString("N");
        var provedor = fixture.CriarProvedor();
        using var _ = provedor;
        var consumidor = ActivatorUtilities.CreateInstance<ConsumidorNotificacoes>(provedor);
        await consumidor.StartAsync(CancellationToken.None);

        try
        {
            await PublicarBrutaAsync(provedor, "{ json inválido", correlacao);

            var registro = await Espera.AtéAsync(
                TimeSpan.FromSeconds(15),
                async () => await BuscarPorCorrelacaoAsync(correlacao),
                r => r is not null,
                "mensagem morta ser registrada");

            Assert.Equal(MensagemMorta.MotivoSchemaInvalido, registro!.Motivo);
            Assert.Contains("json inválido", registro.Payload);
            Assert.Equal(correlacao, registro.CorrelacaoId);
            Assert.False(string.IsNullOrWhiteSpace(registro.IdMensagem));

            // A mensagem continua indo para a DLQ (o registro não muda o roteamento).
            var naDlq = await ConsultarProfundidadeFilaAsync(provedor, "notificacoes.aniversario.dlq");
            Assert.True(naDlq >= 1);

            var metricas = await ConsultarMetricasAsync(provedor);
            Assert.True(metricas.MensagensMortas >= 1);
        }
        finally
        {
            await consumidor.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task SchemaIncompativel_RegistraMensagemMorta()
    {
        var correlacao = Guid.NewGuid().ToString("N");
        var eventoVersaoFutura = JsonSerializer.Serialize(new
        {
            idMensagem = Guid.NewGuid(),
            idNotificacao = 1L,
            idUsuario = 1L,
            ano = 2026,
            dataReferencia = "2026-12-04",
            ocorridoEmUtc = DateTime.UtcNow,
            versaoSchema = 99,
            correlacaoId = correlacao,
        });

        var provedor = fixture.CriarProvedor();
        using var _ = provedor;
        var consumidor = ActivatorUtilities.CreateInstance<ConsumidorNotificacoes>(provedor);
        await consumidor.StartAsync(CancellationToken.None);

        try
        {
            await PublicarBrutaAsync(provedor, eventoVersaoFutura, correlacao);

            var registro = await Espera.AtéAsync(
                TimeSpan.FromSeconds(15),
                async () => await BuscarPorCorrelacaoAsync(correlacao),
                r => r is not null,
                "mensagem com schema incompatível ser registrada");

            Assert.Equal(MensagemMorta.MotivoSchemaInvalido, registro!.Motivo);
            Assert.Contains("99", registro.Payload);
        }
        finally
        {
            await consumidor.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task PayloadGigante_TruncadoAoRegistrar()
    {
        var correlacao = Guid.NewGuid().ToString("N");

        var provedor = fixture.CriarProvedor();
        using var _ = provedor;
        var consumidor = ActivatorUtilities.CreateInstance<ConsumidorNotificacoes>(provedor);
        await consumidor.StartAsync(CancellationToken.None);

        try
        {
            await PublicarBrutaAsync(provedor, new string('x', 5000), correlacao);

            var registro = await Espera.AtéAsync(
                TimeSpan.FromSeconds(15),
                async () => await BuscarPorCorrelacaoAsync(correlacao),
                r => r is not null,
                "mensagem com payload gigante ser registrada");

            Assert.Equal(RegistrarMensagemMorta.TamanhoMaximoPayload, registro!.Payload.Length);
        }
        finally
        {
            await consumidor.StopAsync(CancellationToken.None);
        }
    }

    /// <summary>Publica bytes crus no exchange (sem passar pela Outbox), como um produtor externo faria.</summary>
    private static async Task PublicarBrutaAsync(ServiceProvider provedor, string corpo, string correlacao)
    {
        var rabbit = provedor.GetRequiredService<IOptions<RabbitMqOpcoes>>().Value;
        var fabrica = provedor.GetRequiredService<IRabbitMqFabricaConexoes>();
        await using var conexao = await fabrica.CriarConexaoAsync(CancellationToken.None);
        await using var canal = await conexao.CreateChannelAsync(
            new CreateChannelOptions(false, false), CancellationToken.None);
        await TopologiaRabbit.DeclararAsync(canal, rabbit, CancellationToken.None);

        var propriedades = new BasicProperties
        {
            ContentType = "application/json",
            CorrelationId = correlacao,
            MessageId = Guid.NewGuid().ToString(),
        };
        await canal.BasicPublishAsync(
            rabbit.Exchange, rabbit.RoutingKey, false, propriedades,
            Encoding.UTF8.GetBytes(corpo), CancellationToken.None);
    }

    private async Task<MensagemMorta?> BuscarPorCorrelacaoAsync(string correlacao)
    {
        await using var contexto = fixture.CriarContexto();
        return await contexto.MensagensMortas.AsNoTracking()
            .FirstOrDefaultAsync(m => m.CorrelacaoId == correlacao);
    }

    private static async Task<MetricasResponse> ConsultarMetricasAsync(ServiceProvider provedor)
    {
        using var escopo = provedor.CreateScope();
        return await escopo.ServiceProvider.GetRequiredService<ObterMetricas>()
            .ExecutarAsync(CancellationToken.None);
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
