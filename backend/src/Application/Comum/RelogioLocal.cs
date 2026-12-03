namespace Aniversarios.Application.Comum;

/// <summary>
/// "Hoje" do produto é sempre America/Sao_Paulo (RN-05, ADR-006) — nunca o timezone
/// do host/contêiner. O relógio (TimeProvider) é injetável para testes determinísticos
/// (TEST_STRATEGY.md §1).
/// </summary>
public static class RelogioLocal
{
    public static readonly TimeZoneInfo Fuso =
        TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    /// <summary>Data de hoje no fuso do produto.</summary>
    public static DateOnly DataLocalDeHoje(TimeProvider clock) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Fuso).Date);

    /// <summary>Instante UTC atual (para colunas *_utc).</summary>
    public static DateTime AgoraUtc(TimeProvider clock) => clock.GetUtcNow().UtcDateTime;
}
