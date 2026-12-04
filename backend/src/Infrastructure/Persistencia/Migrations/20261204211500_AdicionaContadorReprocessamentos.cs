using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Aniversarios.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaContadorReprocessamentos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Contador de reprocessamentos manuais da DLQ (freio contra loop
            // DLQ → reprocessa → falha → DLQ). Default 0: notificações
            // existentes começam sem nenhum reprocessamento registrado.
            migrationBuilder.AddColumn<int>(
                name: "reprocessamentos",
                table: "notificacoes_aniversario",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "reprocessamentos",
                table: "notificacoes_aniversario");
        }
    }
}
