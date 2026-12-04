using Aniversarios.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aniversarios.Infrastructure.Persistencia.Configuracoes;

/// <summary>
/// Tabela mensagens_mortas: registro das mensagens descartadas pelo consumer
/// (schema inválido ou erro inesperado). Índice por data de recebimento para
/// a listagem (mais recentes primeiro).
/// </summary>
public class MensagemMortaConfiguracao : IEntityTypeConfiguration<MensagemMorta>
{
    public void Configure(EntityTypeBuilder<MensagemMorta> builder)
    {
        builder.ToTable("mensagens_mortas");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).HasColumnName("id").UseIdentityAlwaysColumn();

        builder.Property(m => m.Payload).HasColumnName("payload").HasColumnType("text").IsRequired();
        builder.Property(m => m.Motivo).HasColumnName("motivo").HasMaxLength(50).IsRequired();
        builder.Property(m => m.CorrelacaoId).HasColumnName("correlacao_id").HasMaxLength(200);
        builder.Property(m => m.IdMensagem).HasColumnName("id_mensagem").HasMaxLength(200);
        builder.Property(m => m.RecebidoEmUtc).HasColumnName("recebido_em_utc").HasColumnType("timestamptz").IsRequired();

        builder.HasIndex(m => m.RecebidoEmUtc).HasDatabaseName("ix_mensagens_mortas_recebido_em");
    }
}
