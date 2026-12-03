using Aniversarios.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aniversarios.Infrastructure.Persistencia.Configuracoes;

/// <summary>
/// Tabela enderecos (DATA_MODEL.md §2).
/// Constraints no banco como última linha de defesa:
/// - FK em cascata (RN-15: excluir usuário remove endereços);
/// - índice parcial único garante NO MÁXIMO um principal por usuário (RN-03/RN-04);
/// - CHECKs de cep (8 dígitos, sem máscara), numero (somente dígitos) e uf (2 letras).
/// </summary>
public class EnderecoConfiguracao : IEntityTypeConfiguration<Endereco>
{
    public void Configure(EntityTypeBuilder<Endereco> builder)
    {
        builder.ToTable("enderecos", t =>
        {
            t.HasCheckConstraint("ck_enderecos_ce_8_digitos", "cep ~ '^\\d{8}$'");
            t.HasCheckConstraint("ck_enderecos_numero_digitos", "numero ~ '^\\d+$'");
            t.HasCheckConstraint("ck_enderecos_uf_2_letras", "uf ~ '^[A-Z]{2}$'");
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").UseIdentityAlwaysColumn();

        builder.Property(e => e.UsuarioId).HasColumnName("usuario_id").IsRequired();
        builder.Property(e => e.Cep).HasColumnName("cep").HasMaxLength(8).IsRequired();
        builder.Property(e => e.Logradouro).HasColumnName("logradouro").HasMaxLength(150).IsRequired();
        builder.Property(e => e.Numero).HasColumnName("numero").HasMaxLength(30).IsRequired();
        builder.Property(e => e.Complemento).HasColumnName("complemento").HasMaxLength(100);
        builder.Property(e => e.Bairro).HasColumnName("bairro").HasMaxLength(100).IsRequired();
        builder.Property(e => e.Cidade).HasColumnName("cidade").HasMaxLength(100).IsRequired();
        builder.Property(e => e.Uf).HasColumnName("uf").HasMaxLength(2).IsRequired();
        builder.Property(e => e.Principal).HasColumnName("principal").IsRequired();
        builder.Property(e => e.DataCadastroUtc).HasColumnName("data_cadastro_utc").HasColumnType("timestamptz").IsRequired();
        builder.Property(e => e.DataAtualizacaoUtc).HasColumnName("data_atualizacao_utc").HasColumnType("timestamptz").IsRequired();

        builder.HasOne(e => e.Usuario).WithMany(u => u.Enderecos)
            .HasForeignKey(e => e.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);

        // "No máximo um principal por usuário": índice parcial único (DATA_MODEL.md §2).
        builder.HasIndex(e => e.UsuarioId).HasDatabaseName("ix_enderecos_usuario");
        builder.HasIndex(e => e.UsuarioId, "ux_enderecos_um_principal_por_usuario")
            .IsUnique()
            .HasFilter("principal = true");
    }
}
