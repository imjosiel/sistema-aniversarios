using Aniversarios.Application.Comum;
using Aniversarios.Application.Email;
using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Aniversarios;
using Aniversarios.Domain.Comum;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Aniversarios.Application.Aniversarios;

/// <summary>Resultado do processamento de UMA mensagem pelo consumer.</summary>
public enum ResultadoProcessamento
{
    /// <summary>E-mail enviado e estado persistido → ACK.</summary>
    Enviada,
    /// <summary>Outro consumer tem o lease, ou já Enviada/Falha → ACK sem reenvio (idempotência).</summary>
    JaReclamadaOuFinalizada,
    /// <summary>Falha transitória dentro do limite → nova tentativa (retry com backoff).</summary>
    FalhaTransitoria,
    /// <summary>Tentativas esgotadas → Falha persistida; mensagem vai para DLQ.</summary>
    Esgotada,
    /// <summary>Mensagem com JSON/schema inválido → registrada como mensagem morta; NACK requeue=false → DLQ.</summary>
    MensagemInvalida,
}

/// <summary>
/// Processa UMA notificação (consumer idempotente, MESSAGING_AND_RELIABILITY.md §6):
/// 1. CLAIM ATÔMICO com lease (ADR-015): UPDATE condicional — em corrida/redelivery,
///    só um consumer vence; os demais recebem 0 linhas → ACK sem reenvio.
/// 2. ACK de efeito só DEPOIS do envio persistido (ADR-008: política escolhida —
///    marca Enviado APÓS o SMTP aceitar; crash na janela pode duplicar o e-mail,
///    possibilidade documentada e aceita).
/// 3. Falha transitória → FalhaTransitoria (retry com backoff no consumer);
///    esgotou → Falha persistida + DLQ. Erro sanitizado (sem stack/segredos).
/// </summary>
public sealed class ProcessarNotificacaoPendente(
    IAniversariosDbContext db,
    IEmailRemetente remetente,
    TimeProvider clock,
    IOptions<RotinaOpcoes> rotina,
    IOptions<EmailOpcoes> email)
{
    public async Task<ResultadoProcessamento> ProcessarAsync(long idNotificacao, DateOnly dataReferencia, CancellationToken cancellationToken)
    {
        var agoraUtc = RelogioLocal.AgoraUtc(clock);

        var reclamou = await db.NotificacoesAniversario
            .Where(n => n.Id == idNotificacao
                        && n.Status == StatusNotificacao.Pendente
                        && (n.ProcessandoAteUtc == null || n.ProcessandoAteUtc < agoraUtc))
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.ProcessandoAteUtc, agoraUtc.AddMinutes(rotina.Value.LeaseMinutos))
                .SetProperty(n => n.Tentativas, n => n.Tentativas + 1), cancellationToken);

        if (reclamou == 0)
            return ResultadoProcessamento.JaReclamadaOuFinalizada;

        var notificacao = await db.NotificacoesAniversario
            .Include(n => n.Usuario)
            .FirstOrDefaultAsync(n => n.Id == idNotificacao, cancellationToken);

        if (notificacao?.Usuario is null)
        {
            // Usuário excluído entre criação e consumo (cascata RN-15) → nada a enviar.
            return ResultadoProcessamento.JaReclamadaOuFinalizada;
        }

        try
        {
            var idade = EmailAniversario.IdadeCompletandoNoAno(notificacao.Usuario.DataNascimento, notificacao.Ano);
            var mensagem = EmailAniversario.Montar(notificacao.Usuario, idade, dataReferencia,
                email.Value.Remetente, email.Value.NomeRemetente);

            await remetente.EnviarAsync(mensagem, cancellationToken);

            notificacao.RegistrarEnvio(RelogioLocal.AgoraUtc(clock));
            notificacao.LiberarProcessamento();
            await db.SaveChangesAsync(cancellationToken);
            return ResultadoProcessamento.Enviada;
        }
        catch (Exception ex)
        {
            var detalhe = Sanitizar(ex);
            notificacao.RegistrarNovaTentativa(detalhe);

            if (notificacao.Tentativas >= rotina.Value.MaxTentativas)
            {
                notificacao.RegistrarFalha(detalhe, RelogioLocal.AgoraUtc(clock));
                notificacao.LiberarProcessamento();
                await db.SaveChangesAsync(cancellationToken);
                return ResultadoProcessamento.Esgotada;
            }

            notificacao.LiberarProcessamento();
            await db.SaveChangesAsync(cancellationToken);
            return ResultadoProcessamento.FalhaTransitoria;
        }
    }

    /// <summary>Mensagem sanitizada para a coluna erro (sem stack trace/segredos — OPERATIONS.md §4).</summary>
    private static string Sanitizar(Exception excecao) =>
        excecao.Message.Length > 500 ? excecao.Message[..500] : excecao.Message;
}
