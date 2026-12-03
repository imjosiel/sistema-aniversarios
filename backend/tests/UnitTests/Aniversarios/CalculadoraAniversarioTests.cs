using Aniversarios.Domain.Aniversarios;
using Xunit;

namespace Aniversarios.UnitTests.Aniversarios;

/// <summary>
/// TDD Fase 4 — RN-05/RN-06: aniversário no fuso do produto; nascidos em 29/02
/// são parabenizados em 28/02 nos anos não bissextos (e em 29/02 nos bissextos).
/// Nascidos em 28/02 CONTINUAM sendo parabenizados em 28/02 de anos não bissextos.
/// </summary>
public class CalculadoraAniversarioTests
{
    [Theory]
    [InlineData(1990, 3, 15, 2026, 3, 15, true)]
    [InlineData(1990, 3, 15, 2026, 3, 14, false)]
    [InlineData(1990, 3, 15, 2026, 3, 16, false)]
    public void AniversarioComum_CaiNoMesmoDiaEMes(int anoN, int mesN, int diaN, int anoR, int mesR, int diaR, bool esperado)
    {
        var resultado = CalculadoraAniversario.EhAniversarianteEm(new(anoN, mesN, diaN), new(anoR, mesR, diaR));
        Assert.Equal(esperado, resultado);
    }

    [Fact]
    public void NascidoEm29Fev_NoAnoBissexto_ÉParabenizadoEm29Fev()
    {
        var nascimento = new DateOnly(2000, 2, 29);
        Assert.True(CalculadoraAniversario.EhAniversarianteEm(nascimento, new(2028, 2, 29))); // 2028 é bissexto
    }

    [Fact]
    public void NascidoEm29Fev_NoAnoNaoBissexto_ÉParabenizadoEm28Fev()
    {
        var nascimento = new DateOnly(2000, 2, 29);
        Assert.True(CalculadoraAniversario.EhAniversarianteEm(nascimento, new(2027, 2, 28))); // 2027 não é bissexto
        Assert.False(CalculadoraAniversario.EhAniversarianteEm(nascimento, new(2027, 2, 27)));
        Assert.False(CalculadoraAniversario.EhAniversarianteEm(nascimento, new(2027, 3, 1)));
    }

    [Fact]
    public void NascidoEm28Fev_ContinuaSendoParabenizadoEm28FevDeAnoNaoBissexto()
    {
        var nascimento = new DateOnly(1995, 2, 28);
        Assert.True(CalculadoraAniversario.EhAniversarianteEm(nascimento, new(2027, 2, 28)));
    }

    [Fact]
    public void NascidoEm29Fev_DataAniversarioNoAnoNaoBissexto_É28Fev()
    {
        Assert.Equal(new DateOnly(2027, 2, 28), CalculadoraAniversario.DataAniversarioNoAno(new(2000, 2, 29), 2027));
        Assert.Equal(new DateOnly(2028, 2, 29), CalculadoraAniversario.DataAniversarioNoAno(new(2000, 2, 29), 2028));
    }

    [Fact]
    public void ViradaDeAno_AniversarioEm31DeDezembro()
    {
        Assert.True(CalculadoraAniversario.EhAniversarianteEm(new(1990, 12, 31), new(2026, 12, 31)));
    }
}
