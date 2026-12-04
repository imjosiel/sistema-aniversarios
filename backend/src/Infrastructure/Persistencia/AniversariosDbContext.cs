using Aniversarios.Application.Persistencia;
using Aniversarios.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace Aniversarios.Infrastructure.Persistencia;

/// <summary>
/// DbContext único (ADR-002 — PostgreSQL fonte de verdade).
/// Implementa IAniversariosDbContext (Application) para os casos de uso dependerem
/// da abstração, não da implementação (setas de dependência apontam para dentro).
/// Mapeamento explícito em Persistencia/Configuracoes (nomes PT/snake_case por ADR-010).
/// </summary>
public class AniversariosDbContext(DbContextOptions<AniversariosDbContext> options)
    : DbContext(options), IAniversariosDbContext
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Endereco> Enderecos => Set<Endereco>();
    public DbSet<NotificacaoAniversario> NotificacoesAniversario => Set<NotificacaoAniversario>();
    public DbSet<MensagemOutbox> Outbox => Set<MensagemOutbox>();
    public DbSet<MensagemMorta> MensagensMortas => Set<MensagemMorta>();
    public DbSet<Administrador> Administradores => Set<Administrador>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AniversariosDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
