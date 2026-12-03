using Aniversarios.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Application.Persistencia;

/// <summary>
/// Abstração do DbContext consumida pelos casos de uso.
/// *Porquê:* manter a dependência apontando para DENTRO (Infrastructure → Application):
/// casos de uso não conhecem a implementação concreta nem o Npgsql (ADR-001).
/// </summary>
public interface IAniversariosDbContext : IDisposable
{
    DbSet<Usuario> Usuarios { get; }
    DbSet<Endereco> Enderecos { get; }
    DbSet<NotificacaoAniversario> NotificacoesAniversario { get; }
    DbSet<MensagemOutbox> Outbox { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
