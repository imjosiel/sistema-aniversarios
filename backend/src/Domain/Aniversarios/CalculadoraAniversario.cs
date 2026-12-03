namespace Aniversarios.Domain.Aniversarios;

/// <summary>
/// RN-05/RN-06: a data "de hoje" é calculada em America/Sao_Paulo pelo caso de uso
/// (RelogioLocal); esta calculadora só decide QUEM faz aniversário naquela data.
/// RN-06: nascidos em 29/02 recebem o parabéns em 28/02 nos anos não bissextos.
/// </summary>
public static class CalculadoraAniversario
{
    public static DateOnly DataAniversarioNoAno(DateOnly nascimento, int ano)
    {
        var ehBissexto = DateTime.IsLeapYear(ano);
        if (nascimento.Month == 2 && nascimento.Day == 29 && !ehBissexto)
            return new DateOnly(ano, 2, 28);

        return new DateOnly(ano, nascimento.Month, nascimento.Day);
    }

    public static bool EhAniversarianteEm(DateOnly nascimento, DateOnly dataReferencia) =>
        DataAniversarioNoAno(nascimento, dataReferencia.Year) == dataReferencia;
}
