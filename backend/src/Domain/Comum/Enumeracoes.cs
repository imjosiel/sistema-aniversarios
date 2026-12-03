namespace Aniversarios.Domain.Comum;

/// <summary>
/// Gênero conforme o desafio (§3.1). Persistido como smallint.
/// Valores explícitos para o contrato do banco não depender de ordem de declaração.
/// </summary>
public enum Genero
{
    Masculino = 1,
    Feminino = 2,
    Outro = 3,
    PrefiroNaoInformar = 4,
}

/// <summary>
/// Estados da notificação conforme o desafio (§3.1) e ADR-010:
/// dead-letter é estado da MENSAGEM (DLQ no RabbitMQ), não da linha.
/// </summary>
public enum StatusNotificacao
{
    Pendente = 1,
    Enviado = 2,
    Falha = 3,
}
