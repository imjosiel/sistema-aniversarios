using Aniversarios.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Aniversarios.Application.Persistencia;

/// <summary>
/// Abstração do DbContext consumida pelos casos de uso.
/// *Porquê:* manter a dependência apontando para DENTRO (Infrastructure → Application):
/// casos de uso não conhecem a implementação concreta nem o Npgsql (ADR-001).
/// Database é exposto para transações explícitas da rotina (notificação + Outbox
/// ATÔMICAS por usuário — Fase 4), sem expor o DbContext concreto.
/// </summary>
public interface IAniversariosDbContext : IDisposable
{
    DatabaseFacade Database { get; }

    DbSet<Usuario> Usuarios { get; }
    DbSet<Endereco> Enderecos { get; }
    DbSet<NotificacaoAniversario> NotificacoesAniversario { get; }
    DbSet<MensagemOutbox> Outbox { get; }
    DbSet<MensagemMorta> MensagensMortas { get; }
    DbSet<Administrador> Administradores { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
