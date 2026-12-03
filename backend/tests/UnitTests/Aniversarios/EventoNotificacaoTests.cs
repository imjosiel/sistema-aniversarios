using System.Text.Json;
using Aniversarios.Application.Aniversarios;
using Xunit;

namespace Aniversarios.UnitTests.Aniversarios;

/// <summary>
/// Contrato da mensagem no broker (MESSAGING_AND_RELIABILITY.md §3, ADR-010 — PT):
/// dados mínimos, sem PII além do necessário; versaoSchema para o consumer validar.
/// </summary>
public class EventoNotificacaoTests
{
    [Fact]
    public void Serializacao_UsaCamposEmPortuguesEVersaoSchema1()
    {
        var evento = new EventoNotificacaoAniversario(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            IdNotificacao: 42,
            IdUsuario: 7,
            Ano: 2026,
            DataReferencia: "2026-12-03",
            OcorridoEmUtc: new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc),
            VersaoSchema: EventoNotificacaoAniversario.VersaoAtual);

        var json = JsonSerializer.Serialize(evento);

        Assert.Contains("\"idMensagem\"", json);
        Assert.Contains("\"idNotificacao\":42", json);
        Assert.Contains("\"idUsuario\":7", json);
        Assert.Contains("\"ano\":2026", json);
        Assert.Contains("\"dataReferencia\":\"2026-12-03\"", json);
        Assert.Contains("\"versaoSchema\":1", json);

        var volta = JsonSerializer.Deserialize<EventoNotificacaoAniversario>(json);
        Assert.NotNull(volta);
        Assert.Equal(42, volta!.IdNotificacao);
        Assert.Equal(1, volta.VersaoSchema);
    }
}
