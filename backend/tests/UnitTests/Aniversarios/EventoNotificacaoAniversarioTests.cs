using System.Text.Json;
using Aniversarios.Application.Aniversarios;
using Xunit;

namespace Aniversarios.UnitTests.Aniversarios;

/// <summary>Contrato da mensagem Rabbit: correlação preservada e compatibilidade v1.</summary>
public class EventoNotificacaoAniversarioTests
{
    [Fact]
    public void Serializacao_PreservaCorrelacao()
    {
        var evento = new EventoNotificacaoAniversario(
            Guid.NewGuid(), 7, 3, 2026, "2026-12-04", DateTime.UtcNow,
            EventoNotificacaoAniversario.VersaoAtual, "correlacao-123");

        var json = JsonSerializer.Serialize(evento);
        var volta = JsonSerializer.Deserialize<EventoNotificacaoAniversario>(json);

        Assert.Contains("\"correlacaoId\":\"correlacao-123\"", json);
        Assert.Equal("correlacao-123", volta!.CorrelacaoId);
        Assert.Equal(7, volta.IdNotificacao);
    }

    [Fact]
    public void EventoAntigo_SemCorrelacao_ContinuaValido()
    {
        const string jsonAntigo = """
            {"idMensagem":"11111111-1111-1111-1111-111111111111","idNotificacao":1,
             "idUsuario":2,"ano":2026,"dataReferencia":"2026-12-04",
             "ocorridoEmUtc":"2026-12-04T08:00:00Z","versaoSchema":1}
            """;

        var evento = JsonSerializer.Deserialize<EventoNotificacaoAniversario>(jsonAntigo);

        Assert.NotNull(evento);
        Assert.Null(evento.CorrelacaoId);
        Assert.Equal(1, evento.VersaoSchema);
    }
}
