using Aniversarios.Domain.Comum;
using Xunit;

namespace Aniversarios.UnitTests.Contratos;

/// <summary>
/// Contrato ADR-010: as enumerações espelham o enunciado do desafio.
/// Fixar nomes/valores impede que uma refatoração mude o contrato do banco e da API sem teste quebrar.
/// </summary>
public class EnumeracoesTests
{
    [Fact]
    public void Genero_DeveConterExatamenteOsValoresDoEnunciado()
    {
        var esperados = new[]
        {
            (Genero.Masculino, 1, "Masculino"),
            (Genero.Feminino, 2, "Feminino"),
            (Genero.Outro, 3, "Outro"),
            (Genero.PrefiroNaoInformar, 4, "PrefiroNaoInformar"),
        };

        var valores = Enum.GetValues<Genero>();

        Assert.Equal(esperados.Length, valores.Length);
        foreach (var (valor, codigo, nome) in esperados)
        {
            Assert.Equal(codigo, (int)valor);
            Assert.Equal(nome, valor.ToString());
        }
    }

    [Fact]
    public void StatusNotificacao_DeveConterExatamentePendenteEnviadoFalha()
    {
        // ADR-010: dead-letter é estado da MENSAGEM (DLQ), não da linha.
        var valores = Enum.GetValues<StatusNotificacao>();

        Assert.Equal(3, valores.Length);
        Assert.Equal(1, (int)StatusNotificacao.Pendente);
        Assert.Equal(2, (int)StatusNotificacao.Enviado);
        Assert.Equal(3, (int)StatusNotificacao.Falha);
    }
}
