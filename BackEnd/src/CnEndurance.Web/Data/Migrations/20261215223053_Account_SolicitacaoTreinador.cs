using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CnEndurance.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class Account_SolicitacaoTreinador : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "solicitacoes_treinador",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bio = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    cref = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    modalidades = table.Column<string[]>(type: "text[]", nullable: false),
                    especialidades = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    mensagem = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    decidido_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    decidido_por_id = table.Column<Guid>(type: "uuid", nullable: true),
                    motivo_recusa = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_solicitacoes_treinador", x => x.id);
                    table.ForeignKey(
                        name: "fk_solicitacoes_treinador_users_decidido_por_id",
                        column: x => x.decidido_por_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_solicitacoes_treinador_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "roles",
                columns: new[] { "id", "concurrency_stamp", "name", "normalized_name" },
                values: new object[] { new Guid("0193f000-0000-7000-8000-000000000003"), "admin", "Admin", "ADMIN" });

            migrationBuilder.CreateIndex(
                name: "ix_solicitacoes_treinador_decidido_por_id",
                table: "solicitacoes_treinador",
                column: "decidido_por_id");

            migrationBuilder.CreateIndex(
                name: "ix_solicitacoes_treinador_status_criado_em",
                table: "solicitacoes_treinador",
                columns: new[] { "status", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "ux_solicitacoes_treinador_pendente",
                table: "solicitacoes_treinador",
                column: "user_id",
                unique: true,
                filter: "status = 'Pendente'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "solicitacoes_treinador");

            migrationBuilder.DeleteData(
                table: "roles",
                keyColumn: "id",
                keyValue: new Guid("0193f000-0000-7000-8000-000000000003"));
        }
    }
}
