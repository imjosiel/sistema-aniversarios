using Aniversarios.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aniversarios.Infrastructure.Persistencia.Configuracoes;

/// <summary>
/// Tabela outbox (DATA_MODEL.md §4). Índice parcial para varredura de pendentes pelo
/// publisher (claim com FOR UPDATE SKIP LOCKED — Fase 4, MESSAGING_AND_RELIABILITY.md §9).
/// </summary>
public class MensagemOutboxConfiguracao : IEntityTypeConfiguration<MensagemOutbox>
{
    public void Configure(EntityTypeBuilder<MensagemOutbox> builder)
    {
        builder.ToTable("outbox");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).HasColumnName("id");

        builder.Property(m => m.TipoEvento).HasColumnName("tipo_evento").HasMaxLength(200).IsRequired();
        builder.Property(m => m.AggregateId).HasColumnName("aggregate_id").IsRequired();
        builder.Property(m => m.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
        builder.Property(m => m.OcorridoEmUtc).HasColumnName("ocorrido_em_utc").HasColumnType("timestamptz").IsRequired();
        builder.Property(m => m.PublicadoEmUtc).HasColumnName("publicado_em_utc").HasColumnType("timestamptz");
        builder.Property(m => m.Tentativas).HasColumnName("tentativas").IsRequired();
        builder.Property(m => m.ProximaTentativaEmUtc).HasColumnName("proxima_tentativa_em_utc").HasColumnType("timestamptz");
        builder.Property(m => m.UltimoErro).HasColumnName("ultimo_erro").HasColumnType("text");

        builder.HasIndex(m => new { m.ProximaTentativaEmUtc, m.OcorridoEmUtc })
            .HasDatabaseName("ix_outbox_pendentes")
            .HasFilter("publicado_em_utc IS NULL");
    }
}
