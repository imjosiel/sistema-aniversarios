using Aniversarios.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aniversarios.Infrastructure.Persistencia.Configuracoes;

/// <summary>Tabela usuarios (DATA_MODEL.md §1). Unicidade de e-mail case-insensitive via email_normalizado (RN-01).</summary>
public class UsuarioConfiguracao : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.ToTable("usuarios");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).HasColumnName("id").UseIdentityAlwaysColumn();

        builder.Property(u => u.Nome).HasColumnName("nome").HasMaxLength(100).IsRequired();
        builder.Property(u => u.Sobrenome).HasColumnName("sobrenome").HasMaxLength(100).IsRequired();
        builder.Property(u => u.Email).HasColumnName("email").HasMaxLength(320).IsRequired();
        builder.Property(u => u.EmailNormalizado).HasColumnName("email_normalizado").HasMaxLength(320).IsRequired();
        builder.Property(u => u.Genero).HasColumnName("genero").IsRequired();
        builder.Property(u => u.DataNascimento).HasColumnName("data_nascimento").IsRequired();
        builder.Property(u => u.DataCadastroUtc).HasColumnName("data_cadastro_utc").HasColumnType("timestamptz").IsRequired();
        builder.Property(u => u.DataAtualizacaoUtc).HasColumnName("data_atualizacao_utc").HasColumnType("timestamptz").IsRequired();

        builder.HasIndex(u => u.EmailNormalizado).IsUnique().HasDatabaseName("ix_usuarios_email_normalizado_unico");
        builder.HasMany(u => u.Enderecos).WithOne(e => e.Usuario!)
            .HasForeignKey(e => e.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(u => u.Enderecos).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
