using Aniversarios.Application.Aniversarios;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Aniversarios.Worker.Trabalhos;

/// <summary>
/// Agendador diário (ADR-013 — BackgroundService, sem dependência extra):
/// - horário configurável (Rotina__Horario, padrão 08:00) no fuso fixo do
///   produto, America/Sao_Paulo (RN-05/ADR-006). A variável Rotina__Timezone
///   existe na configuração e é registrada no log, mas é apenas informativa:
///   o fuso não é configurável de ponta a ponta (ver docs/DECISOES.md);
/// - reutiliza EXATAMENTE o caso de uso do disparo manual (desafio §5.1) — a
///   unique (usuario_id, ano) protege contra duplicidade em qualquer cenário;
/// - reinicialização: se o horário de hoje já passou ao subir
///   (Rotina__ExecutarPendentesNaInicializacao=true), executa de imediato — a
///   execução é idempotente, então "recuperar" nunca duplica e-mail.
/// </summary>
public sealed class AgendadorRotina(
    IServiceScopeFactory escopos,
    IOptions<RotinaOpcoes> opcoes,
    ILogger<AgendadorRotina> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Agendador iniciado — horário configurado: {Horario} {Fuso}",
            opcoes.Value.Horario, opcoes.Value.Timezone);

        if (opcoes.Value.ExecutarPendentesNaInicializacao &&
            AgoraNoFuso().TimeOfDay > HorarioConfigurado())
        {
            logger.LogInformation("Horário de hoje já passou no fuso do produto; executando rotina pendente na inicialização");
            await ExecutarRotinaAsync("inicializacao", stoppingToken);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var proximaExecucaoUtc = ProximaExecucaoUtc();
            logger.LogInformation("Próxima execução agendada para {Proxima:yyyy-MM-dd HH:mm} UTC", proximaExecucaoUtc);
            await Task.Delay(proximaExecucaoUtc - DateTime.UtcNow, stoppingToken);
            await ExecutarRotinaAsync("agendada", stoppingToken);
        }
    }

    private async Task ExecutarRotinaAsync(string origem, CancellationToken stoppingToken)
    {
        try
        {
            using var escopo = escopos.CreateScope();
            var casoDeUso = escopo.ServiceProvider.GetRequiredService<ExecutarRotinaAniversarios>();
            var correlacao = Guid.NewGuid().ToString(); // origem não HTTP: gera sua própria correlação
            var resultado = await casoDeUso.ExecutarAsync(dataReferencia: null, stoppingToken, correlacao);
            logger.LogInformation(
                "Rotina ({Origem}) para {Data}: {Total} aniversariantes, {Novas} novas notificações, {Ja} já processadas (correlação {Correlacao})",
                origem, resultado.DataReferencia, resultado.TotalAniversariantes,
                resultado.NovasNotificacoes, resultado.JaProcessadas, correlacao);
        }
        catch (Exception ex)
        {
            // A falha de UMA execução não derruba o agendador; a próxima roda amanhã
            // (ou manualmente pelo endpoint, que usa o mesmo caso de uso idempotente).
            logger.LogError(ex, "Falha na execução ({Origem}) da rotina de aniversariantes", origem);
        }
    }

    private DateTime ProximaExecucaoUtc()
    {
        var agora = AgoraNoFuso();
        var hojeNoHorario = agora.Date.Add(HorarioConfigurado());
        var proximaLocal = hojeNoHorario > agora ? hojeNoHorario : hojeNoHorario.AddDays(1);
        return TimeZoneInfo.ConvertTimeToUtc(proximaLocal, Fuso());
    }

    private DateTime AgoraNoFuso() => TimeZoneInfo.ConvertTime(DateTime.UtcNow, Fuso());

    private TimeSpan HorarioConfigurado() =>
        TimeSpan.TryParse(opcoes.Value.Horario, out var horario) ? horario : new TimeSpan(8, 0, 0);

    private static TimeZoneInfo Fuso() =>
        TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
}
