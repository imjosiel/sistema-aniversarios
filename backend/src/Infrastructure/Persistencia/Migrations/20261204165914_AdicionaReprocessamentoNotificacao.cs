using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Aniversarios.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaReprocessamentoNotificacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "reprocessado_em_utc",
                table: "notificacoes_aniversario",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "reprocessado_por",
                table: "notificacoes_aniversario",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "reprocessado_em_utc",
                table: "notificacoes_aniversario");

            migrationBuilder.DropColumn(
                name: "reprocessado_por",
                table: "notificacoes_aniversario");
        }
    }
}
