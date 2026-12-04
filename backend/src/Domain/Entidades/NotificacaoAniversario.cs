using Aniversarios.Domain.Comum;

namespace Aniversarios.Domain.Entidades;

/// <summary>
/// Intenção/resultado de um parabéns por usuário/ano (DATA_MODEL.md §3).
/// Chave única (usuario_id, ano) no banco é a proteção definitiva contra duplicidade
/// em execuções manuais, agendadas ou concorrentes (RN-07/RN-08, ADR-005).
/// Exclusão em cascata com o usuário (decisão aprovada, RN-15).
/// </summary>
public class NotificacaoAniversario
{
    public long Id { get; private set; }
    public long UsuarioId { get; private set; }

    /// <summary>Ano-calendário da notificação (não o ano de nascimento).</summary>
    public int Ano { get; private set; }

    public StatusNotificacao Status { get; private set; }
    public int Tentativas { get; private set; }
    public DateTime? DataEnvioUtc { get; private set; }

    /// <summary>Último erro, sempre sanitizado antes de persistir (sem stack trace/segredos).</summary>
    public string? Erro { get; private set; }

    /// <summary>
    /// Lease de processamento (ADR-015): garante claim ATÔMICO entre consumidores
    /// concorrentes/redeliveries (UPDATE condicional). Expirado = recuperável pelo
    /// publisher (rescan) sem duplicar efeito (o envio só ocorre com o lease).
    /// </summary>
    public DateTime? ProcessandoAteUtc { get; private set; }

    /// <summary>Auditoria do reprocessamento da DLQ (quem e quando reenfileirou o evento).</summary>
    public DateTime? ReprocessadoEmUtc { get; private set; }
    public long? ReprocessadoPor { get; private set; }

    /// <summary>
    /// Quantos reprocessamentos manuais da DLQ esta notificação já sofreu.
    /// Freio contra loop DLQ → reprocessa → falha → DLQ (causa determinística):
    /// o limite é de 3 reprocessamentos e o contador NÃO é zerado pelo
    /// reprocessamento — só <see cref="Tentativas"/> é.
    /// </summary>
    public int Reprocessamentos { get; private set; }

    public Usuario? Usuario { get; private set; }

    private NotificacaoAniversario() { } // EF Core

    public NotificacaoAniversario(long usuarioId, int ano)
    {
        UsuarioId = usuarioId;
        Ano = ano;
        Status = StatusNotificacao.Pendente;
        Tentativas = 0;
    }

    /// <summary>Transições de estado completas entram na Fase 4, com testes (consumer idempotente).</summary>
    public void RegistrarEnvio(DateTime quandoUtc)
    {
        Status = StatusNotificacao.Enviado;
        DataEnvioUtc = quandoUtc;
        Erro = null;
    }

    public void RegistrarFalha(string erro, DateTime quandoUtc)
    {
        Status = StatusNotificacao.Falha;
        Erro = erro;
        DataEnvioUtc = null;
    }

    public void RegistrarNovaTentativa(string? erro)
    {
        Tentativas++;
        Erro = erro;
    }

    /// <summary>Encerra o lease (sucesso, falha registrada ou nova tentativa agendada).</summary>
    public void LiberarProcessamento() => ProcessandoAteUtc = null;
}
