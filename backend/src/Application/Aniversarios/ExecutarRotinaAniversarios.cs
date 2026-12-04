using System.Text.Json;
using Aniversarios.Application.Comum;
using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Aniversarios.Application.Aniversarios;

/// <summary>Configuração da rotina (Rotina__* — desafio §5.2: nada fixo no código).</summary>
public sealed class RotinaOpcoes
{
    public const string Secao = "Rotina";
    public string Horario { get; set; } = "08:00";
    public string Timezone { get; set; } = "America/Sao_Paulo";
    public int MaxTentativas { get; set; } = 5;
    public int RetryBaseSegundos { get; set; } = 5;
    public int LeaseMinutos { get; set; } = 2;
    public bool ExecutarPendentesNaInicializacao { get; set; } = true;
}

/// <summary>Resultado do disparo (202 do endpoint e log do agendador).</summary>
public sealed record RotinaExecutadaResponse(
    DateOnly DataReferencia,
    int TotalAniversariantes,
    int NovasNotificacoes,
    int JaProcessadas);

/// <summary>
/// POST /api/v1/rotinas/aniversariantes/execucoes e agendador diário usam ESTE caso
/// de uso (mesma lógica, mesmas proteções — desafio §3.2/§5.1).
///
/// Para cada aniversariante, notificação + mensagem Outbox nascem na MESMA transação
/// (ADR-003). Conflito da unique (usuario_id, ano) em corrida = "já processado"
/// (DATA_MODEL.md §5), NUNCA falha global. O pre-filtro evita o caminho comum;
/// a constraint é a última defesa (RN-07/RN-08, ADR-005).
/// </summary>
public sealed class ExecutarRotinaAniversarios(IAniversariosDbContext db, TimeProvider clock)
{
    public async Task<RotinaExecutadaResponse> ExecutarAsync(
        DateOnly? dataReferencia, CancellationToken cancellationToken, string? correlacaoId = null)
    {
        var hoje = dataReferencia ?? RelogioLocal.DataLocalDeHoje(clock);
        var ano = hoje.Year;

        var aniversariantes = await BuscarAniversariantes.ConsultarAsync(db, hoje, cancellationToken);
        var ids = aniversariantes.Select(u => u.Id).ToList();

        var jaProcessados = (await db.NotificacoesAniversario
            .Where(n => n.Ano == ano && ids.Contains(n.UsuarioId))
            .Select(n => n.UsuarioId)
            .ToListAsync(cancellationToken)).ToHashSet();

        var ocorridoUtc = RelogioLocal.AgoraUtc(clock);
        var novas = 0;

        foreach (var usuario in aniversariantes)
        {
            if (jaProcessados.Contains(usuario.Id))
                continue;

            try
            {
                await using var transacao = await db.Database.BeginTransactionAsync(cancellationToken);

                var notificacao = new NotificacaoAniversario(usuario.Id, ano);
                db.NotificacoesAniversario.Add(notificacao);
                await db.SaveChangesAsync(cancellationToken); // Id atribuído dentro da transação

                var evento = new EventoNotificacaoAniversario(
                    Guid.NewGuid(),
                    notificacao.Id,
                    usuario.Id,
                    ano,
                    hoje.ToString("yyyy-MM-dd"),
                    ocorridoUtc,
                    EventoNotificacaoAniversario.VersaoAtual,
                    correlacaoId);

                db.Outbox.Add(new MensagemOutbox(
                    EventoNotificacaoAniversario.TipoEvento,
                    notificacao.Id,
                    JsonSerializer.Serialize(evento),
                    ocorridoUtc));
                await db.SaveChangesAsync(cancellationToken);

                await transacao.CommitAsync(cancellationToken);
                novas++;
            }
            catch (DbUpdateException)
            {
                // Perdeu a corrida da unique → outra execução criou a notificação.
                jaProcessados.Add(usuario.Id);
            }
        }

        return new RotinaExecutadaResponse(hoje, aniversariantes.Count, novas, aniversariantes.Count - novas);
    }
}
