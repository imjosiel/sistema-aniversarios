using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Aniversarios.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class LeaseProcessamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "processando_ate_utc",
                table: "notificacoes_aniversario",
                type: "timestamptz",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "processando_ate_utc",
                table: "notificacoes_aniversario");
        }
    }
}
