using Aniversarios.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aniversarios.Infrastructure.Persistencia.Configuracoes;

/// <summary>
/// Tabela notificacoes_aniversario (DATA_MODEL.md §3).
/// Unique (usuario_id, ano): proteção definitiva contra duplicidade do RN-07/RN-08
/// (execuções manuais, agendadas ou concorrentes). FK em cascata (RN-15, decisão aprovada).
/// </summary>
public class NotificacaoAniversarioConfiguracao : IEntityTypeConfiguration<NotificacaoAniversario>
{
    public void Configure(EntityTypeBuilder<NotificacaoAniversario> builder)
    {
        builder.ToTable("notificacoes_aniversario");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).HasColumnName("id").UseIdentityAlwaysColumn();

        builder.Property(n => n.UsuarioId).HasColumnName("usuario_id").IsRequired();
        builder.Property(n => n.Ano).HasColumnName("ano").IsRequired();
        builder.Property(n => n.Status).HasColumnName("status").IsRequired();
        builder.Property(n => n.Tentativas).HasColumnName("tentativas").IsRequired();
        builder.Property(n => n.DataEnvioUtc).HasColumnName("data_envio_utc").HasColumnType("timestamptz");
        builder.Property(n => n.Erro).HasColumnName("erro").HasColumnType("text");
        builder.Property(n => n.ProcessandoAteUtc).HasColumnName("processando_ate_utc").HasColumnType("timestamptz");
        builder.Property(n => n.ReprocessadoEmUtc).HasColumnName("reprocessado_em_utc").HasColumnType("timestamptz");
        builder.Property(n => n.ReprocessadoPor).HasColumnName("reprocessado_por");
        builder.Property(n => n.Reprocessamentos).HasColumnName("reprocessamentos").IsRequired();

        builder.HasOne(n => n.Usuario).WithMany()
            .HasForeignKey(n => n.UsuarioId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(n => new { n.UsuarioId, n.Ano }, "ux_notificacoes_usuario_ano").IsUnique();
        builder.HasIndex(n => n.Status).HasDatabaseName("ix_notificacoes_status");
        builder.HasIndex(n => n.DataEnvioUtc).HasDatabaseName("ix_notificacoes_data_envio");
    }
}
