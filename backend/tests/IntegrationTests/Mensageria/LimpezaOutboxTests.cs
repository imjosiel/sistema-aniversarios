using Aniversarios.Application;
using Aniversarios.Domain.Entidades;
using Aniversarios.Infrastructure;
using Aniversarios.Infrastructure.Mensageria;
using Aniversarios.IntegrationTests.Infraestrutura;
using Aniversarios.Worker.Trabalhos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Aniversarios.IntegrationTests.Mensageria;

/// <summary>
/// Limpeza da Outbox publicada (retenção configurável Outbox__RetencaoDias):
/// só remove publicada antiga; publicada recente e pendente antiga NUNCA saem.
/// PostgreSQL REAL (Testcontainers).
/// </summary>
[Collection("postgres")]
public class LimpezaOutboxTests(PostgresFixture fixture)
{
    private ServiceProvider CriarProvedor(int retencaoDias)
    {
        var configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = fixture.ConnectionString,
                ["Outbox:RetencaoDias"] = retencaoDias.ToString(),
            })
            .Build();

        return new ServiceCollection()
            .AddLogging()
            .AddAplicacao()
            .AddInfrastructure(configuracao)
            .BuildServiceProvider();
    }

    private async Task<(Guid PublicadaAntiga, Guid PublicadaRecente, Guid PendenteAntiga)> SemearAsync()
    {
        await using var contexto = fixture.CriarContexto();
        var agora = DateTime.UtcNow;

        var publicadaAntiga = new MensagemOutbox("EventoTeste", 1, "{}", agora.AddDays(-40));
        publicadaAntiga.MarcarPublicado(agora.AddDays(-40));
        var publicadaRecente = new MensagemOutbox("EventoTeste", 2, "{}", agora.AddHours(-1));
        publicadaRecente.MarcarPublicado(agora.AddHours(-1));
        var pendenteAntiga = new MensagemOutbox("EventoTeste", 3, "{}", agora.AddDays(-40));

        contexto.Outbox.AddRange(publicadaAntiga, publicadaRecente, pendenteAntiga);
        await contexto.SaveChangesAsync();
        return (publicadaAntiga.Id, publicadaRecente.Id, pendenteAntiga.Id);
    }

    private async Task<bool> ExisteOutboxAsync(Guid id)
    {
        await using var contexto = fixture.CriarContexto();
        return await contexto.Outbox.AsNoTracking().AnyAsync(m => m.Id == id);
    }

    [Fact]
    public async Task Limpeza_RemoveSoPublicadaAntiga_PendenteAntigaPermanece()
    {
        var (publicadaAntiga, publicadaRecente, pendenteAntiga) = await SemearAsync();

        using var provedor = CriarProvedor(retencaoDias: 30);
        using var escopo = provedor.CreateScope();
        var removidas = await escopo.ServiceProvider.GetRequiredService<IOutboxPublicador>()
            .LimparPublicadasAntigasAsync(CancellationToken.None);

        // >= 1: o banco é compartilhado com a collection e outros testes podem
        // ter deixado publicadas antigas; o garantido é o comportamento por linha.
        Assert.True(removidas >= 1);
        Assert.False(await ExisteOutboxAsync(publicadaAntiga));
        Assert.True(await ExisteOutboxAsync(publicadaRecente));
        Assert.True(await ExisteOutboxAsync(pendenteAntiga));
    }

    [Fact]
    public async Task Limpeza_RetencaoZero_RemoveTodasPublicadas_MantemPendentes()
    {
        var (publicadaAntiga, publicadaRecente, pendenteAntiga) = await SemearAsync();

        using var provedor = CriarProvedor(retencaoDias: 0);
        using var escopo = provedor.CreateScope();
        var removidas = await escopo.ServiceProvider.GetRequiredService<IOutboxPublicador>()
            .LimparPublicadasAntigasAsync(CancellationToken.None);

        Assert.True(removidas >= 2);
        Assert.False(await ExisteOutboxAsync(publicadaAntiga));
        Assert.False(await ExisteOutboxAsync(publicadaRecente));
        Assert.True(await ExisteOutboxAsync(pendenteAntiga));
    }

    [Fact]
    public async Task Limpeza_RetencaoDe1Dia_RespeitaORetencaoConfigurada()
    {
        var (publicadaAntiga, publicadaRecente, pendenteAntiga) = await SemearAsync();

        using var provedor = CriarProvedor(retencaoDias: 1);
        using var escopo = provedor.CreateScope();
        await escopo.ServiceProvider.GetRequiredService<IOutboxPublicador>()
            .LimparPublicadasAntigasAsync(CancellationToken.None);

        Assert.False(await ExisteOutboxAsync(publicadaAntiga));
        Assert.True(await ExisteOutboxAsync(publicadaRecente));
        Assert.True(await ExisteOutboxAsync(pendenteAntiga));
    }

    [Fact]
    public async Task LimpadorOutbox_ExecutaLimpezaNaInicializacao()
    {
        var (publicadaAntiga, _, pendenteAntiga) = await SemearAsync();

        using var provedor = CriarProvedor(retencaoDias: 30);
        var limpador = ActivatorUtilities.CreateInstance<LimpadorOutbox>(provedor);
        await limpador.StartAsync(CancellationToken.None);

        try
        {
            await Espera.AtéAsync(
                TimeSpan.FromSeconds(10),
                async () => await ExisteOutboxAsync(publicadaAntiga),
                existe => !existe,
                "limpador remover a publicada antiga na inicialização");
            Assert.True(await ExisteOutboxAsync(pendenteAntiga));
        }
        finally
        {
            await limpador.StopAsync(CancellationToken.None);
        }
    }
}
