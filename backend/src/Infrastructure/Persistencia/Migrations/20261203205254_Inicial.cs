using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Aniversarios.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "outbox",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_evento = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    aggregate_id = table.Column<long>(type: "bigint", nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    ocorrido_em_utc = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    publicado_em_utc = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    tentativas = table.Column<int>(type: "integer", nullable: false),
                    proxima_tentativa_em_utc = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    ultimo_erro = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "usuarios",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    sobrenome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    email_normalizado = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    genero = table.Column<int>(type: "integer", nullable: false),
                    data_nascimento = table.Column<DateOnly>(type: "date", nullable: false),
                    data_cadastro_utc = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    data_atualizacao_utc = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usuarios", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "enderecos",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    usuario_id = table.Column<long>(type: "bigint", nullable: false),
                    cep = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    logradouro = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    numero = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    complemento = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    bairro = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    cidade = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    uf = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    principal = table.Column<bool>(type: "boolean", nullable: false),
                    data_cadastro_utc = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    data_atualizacao_utc = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_enderecos", x => x.id);
                    table.CheckConstraint("ck_enderecos_ce_8_digitos", "cep ~ '^\\d{8}$'");
                    table.CheckConstraint("ck_enderecos_numero_digitos", "numero ~ '^\\d+$'");
                    table.CheckConstraint("ck_enderecos_uf_2_letras", "uf ~ '^[A-Z]{2}$'");
                    table.ForeignKey(
                        name: "FK_enderecos_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "notificacoes_aniversario",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    usuario_id = table.Column<long>(type: "bigint", nullable: false),
                    ano = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    tentativas = table.Column<int>(type: "integer", nullable: false),
                    data_envio_utc = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    erro = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notificacoes_aniversario", x => x.id);
                    table.ForeignKey(
                        name: "FK_notificacoes_aniversario_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_enderecos_usuario",
                table: "enderecos",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ux_enderecos_um_principal_por_usuario",
                table: "enderecos",
                column: "usuario_id",
                unique: true,
                filter: "principal = true");

            migrationBuilder.CreateIndex(
                name: "ix_notificacoes_data_envio",
                table: "notificacoes_aniversario",
                column: "data_envio_utc");

            migrationBuilder.CreateIndex(
                name: "ix_notificacoes_status",
                table: "notificacoes_aniversario",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ux_notificacoes_usuario_ano",
                table: "notificacoes_aniversario",
                columns: new[] { "usuario_id", "ano" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_outbox_pendentes",
                table: "outbox",
                columns: new[] { "proxima_tentativa_em_utc", "ocorrido_em_utc" },
                filter: "publicado_em_utc IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_usuarios_email_normalizado_unico",
                table: "usuarios",
                column: "email_normalizado",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "enderecos");

            migrationBuilder.DropTable(
                name: "notificacoes_aniversario");

            migrationBuilder.DropTable(
                name: "outbox");

            migrationBuilder.DropTable(
                name: "usuarios");
        }
    }
}
