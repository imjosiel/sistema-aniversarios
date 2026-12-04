using Aniversarios.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aniversarios.Infrastructure.Persistencia.Configuracoes;

/// <summary>
/// Tabela administradores (diferencial JWT §9.2). Unicidade de e-mail case-insensitive
/// via email_normalizado; a senha existe APENAS como hash BCrypt (nunca em claro).
/// </summary>
public class AdministradorConfiguracao : IEntityTypeConfiguration<Administrador>
{
    public void Configure(EntityTypeBuilder<Administrador> builder)
    {
        builder.ToTable("administradores");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).HasColumnName("id").UseIdentityAlwaysColumn();

        builder.Property(a => a.Email).HasColumnName("email").HasMaxLength(320).IsRequired();
        builder.Property(a => a.EmailNormalizado).HasColumnName("email_normalizado").HasMaxLength(320).IsRequired();
        builder.Property(a => a.SenhaHash).HasColumnName("senha_hash").HasMaxLength(100).IsRequired();
        builder.Property(a => a.DataCriacaoUtc).HasColumnName("data_criacao_utc").HasColumnType("timestamptz").IsRequired();
        builder.Property(a => a.DataAtualizacaoUtc).HasColumnName("data_atualizacao_utc").HasColumnType("timestamptz").IsRequired();

        builder.HasIndex(a => a.EmailNormalizado).IsUnique()
            .HasDatabaseName("ix_administradores_email_normalizado_unico");
    }
}
