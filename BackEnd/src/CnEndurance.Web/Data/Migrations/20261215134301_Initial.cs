using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace CnEndurance.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "data_protection_keys",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    friendly_name = table.Column<string>(type: "text", nullable: true),
                    xml = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_data_protection_keys", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "roles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    normalized_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    concurrency_stamp = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_roles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    telefone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    foto_perfil_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    data_nascimento = table.Column<DateOnly>(type: "date", nullable: true),
                    unidade_distancia = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    tema = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    consentimento_dados_saude_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    termos_aceitos_versao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    normalized_user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    normalized_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    email_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: true),
                    security_stamp = table.Column<string>(type: "text", nullable: true),
                    concurrency_stamp = table.Column<string>(type: "text", nullable: true),
                    phone_number = table.Column<string>(type: "text", nullable: true),
                    phone_number_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                    two_factor_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    lockout_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lockout_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    access_failed_count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "role_claims",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_type = table.Column<string>(type: "text", nullable: true),
                    claim_value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_role_claims", x => x.id);
                    table.ForeignKey(
                        name: "fk_role_claims_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "athlete_goals",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    modalidade = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    data = table.Column<DateOnly>(type: "date", nullable: true),
                    distancia_m = table.Column<int>(type: "integer", nullable: true),
                    tempo_alvo_seg = table.Column<int>(type: "integer", nullable: true),
                    local = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    prioridade = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    resultado_tempo_seg = table.Column<int>(type: "integer", nullable: true),
                    resultado_comentario = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    criado_por_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_athlete_goals", x => x.id);
                    table.ForeignKey(
                        name: "fk_athlete_goals_users_athlete_id",
                        column: x => x.athlete_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_athlete_goals_users_criado_por_id",
                        column: x => x.criado_por_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "athlete_groups",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    coach_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    cor = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: true),
                    descricao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_athlete_groups", x => x.id);
                    table.ForeignKey(
                        name: "fk_athlete_groups_users_coach_id",
                        column: x => x.coach_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "athlete_profiles",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    objetivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    nivel_experiencia = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    sexo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    peso_kg = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    observacoes_saude = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_athlete_profiles", x => x.user_id);
                    table.ForeignKey(
                        name: "fk_athlete_profiles_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "athlete_zones",
                columns: table => new
                {
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    modalidade = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    pace_limiar_seg_km = table.Column<int>(type: "integer", nullable: true),
                    ftp_watts = table.Column<int>(type: "integer", nullable: true),
                    css_seg100m = table.Column<int>(type: "integer", nullable: true),
                    fc_limiar = table.Column<int>(type: "integer", nullable: true),
                    fc_max = table.Column<int>(type: "integer", nullable: true),
                    fc_repouso = table.Column<int>(type: "integer", nullable: true),
                    metodo_fc = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    zonas = table.Column<string>(type: "jsonb", nullable: true),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_por_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_athlete_zones", x => new { x.athlete_id, x.modalidade });
                    table.ForeignKey(
                        name: "fk_athlete_zones_users_athlete_id",
                        column: x => x.athlete_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_athlete_zones_users_atualizado_por_id",
                        column: x => x.atualizado_por_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "coach_profiles",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bio = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    cref = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    modalidades = table.Column<string[]>(type: "text[]", nullable: false),
                    especialidades = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    codigo_convite = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    aceitando_alunos = table.Column<bool>(type: "boolean", nullable: false),
                    modelo_zonas_padrao = table.Column<string>(type: "jsonb", nullable: true),
                    cor_no_calendario = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_coach_profiles", x => x.user_id);
                    table.ForeignKey(
                        name: "fk_coach_profiles_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "coaching_relationships",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coach_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    origem = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    modalidades = table.Column<string[]>(type: "text[]", nullable: false),
                    foco = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    mensagem_solicitacao = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    solicitado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    respondido_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    encerrado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_coaching_relationships", x => x.id);
                    table.CheckConstraint("ck_coaching_relationships_nao_si_mesmo", "athlete_id <> coach_id");
                    table.ForeignKey(
                        name: "fk_coaching_relationships_users_athlete_id",
                        column: x => x.athlete_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_coaching_relationships_users_coach_id",
                        column: x => x.coach_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "load_alerts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coach_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    detalhe = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    resolvido_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_load_alerts", x => x.id);
                    table.ForeignKey(
                        name: "fk_load_alerts_users_athlete_id",
                        column: x => x.athlete_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_load_alerts_users_coach_id",
                        column: x => x.coach_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "notifications",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    titulo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    mensagem = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    lida_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notifications", x => x.id);
                    table.ForeignKey(
                        name: "fk_notifications_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "push_subscriptions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    endpoint = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    p256dh = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    auth = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    user_agent = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_push_subscriptions", x => x.id);
                    table.ForeignKey(
                        name: "fk_push_subscriptions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "training_plans",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    coach_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    descricao = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    numero_semanas = table.Column<int>(type: "integer", nullable: false),
                    objetivo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    tags = table.Column<List<string>>(type: "text[]", nullable: false),
                    arquivado = table.Column<bool>(type: "boolean", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_training_plans", x => x.id);
                    table.CheckConstraint("ck_training_plans_semanas", "numero_semanas BETWEEN 1 AND 104");
                    table.ForeignKey(
                        name: "fk_training_plans_users_coach_id",
                        column: x => x.coach_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_claims",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_type = table.Column<string>(type: "text", nullable: true),
                    claim_value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_claims", x => x.id);
                    table.ForeignKey(
                        name: "fk_user_claims_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_logins",
                columns: table => new
                {
                    login_provider = table.Column<string>(type: "text", nullable: false),
                    provider_key = table.Column<string>(type: "text", nullable: false),
                    provider_display_name = table.Column<string>(type: "text", nullable: true),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_logins", x => new { x.login_provider, x.provider_key });
                    table.ForeignKey(
                        name: "fk_user_logins_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_roles",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_roles", x => new { x.user_id, x.role_id });
                    table.ForeignKey(
                        name: "fk_user_roles_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_user_roles_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_tokens",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    login_provider = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_tokens", x => new { x.user_id, x.login_provider, x.name });
                    table.ForeignKey(
                        name: "fk_user_tokens_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "workout_templates",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    coach_id = table.Column<Guid>(type: "uuid", nullable: false),
                    modalidade = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    descricao = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    estrutura = table.Column<string>(type: "jsonb", nullable: false),
                    distancia_estimada_m = table.Column<int>(type: "integer", nullable: true),
                    duracao_estimada_seg = table.Column<int>(type: "integer", nullable: true),
                    tags = table.Column<List<string>>(type: "text[]", nullable: false),
                    arquivado = table.Column<bool>(type: "boolean", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_workout_templates", x => x.id);
                    table.ForeignKey(
                        name: "fk_workout_templates_users_coach_id",
                        column: x => x.coach_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "athlete_group_members",
                columns: table => new
                {
                    group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    adicionado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_athlete_group_members", x => new { x.group_id, x.athlete_id });
                    table.ForeignKey(
                        name: "fk_athlete_group_members_athlete_groups_group_id",
                        column: x => x.group_id,
                        principalTable: "athlete_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_athlete_group_members_users_athlete_id",
                        column: x => x.athlete_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "plan_assignments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coach_id = table.Column<Guid>(type: "uuid", nullable: false),
                    data_inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plan_assignments", x => x.id);
                    table.ForeignKey(
                        name: "fk_plan_assignments_training_plans_plan_id",
                        column: x => x.plan_id,
                        principalTable: "training_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_plan_assignments_users_athlete_id",
                        column: x => x.athlete_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_plan_assignments_users_coach_id",
                        column: x => x.coach_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "assignment_batches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    coach_id = table.Column<Guid>(type: "uuid", nullable: false),
                    origem = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    template_id = table.Column<Guid>(type: "uuid", nullable: true),
                    destinatarios = table.Column<string>(type: "jsonb", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_assignment_batches", x => x.id);
                    table.ForeignKey(
                        name: "fk_assignment_batches_users_coach_id",
                        column: x => x.coach_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_assignment_batches_workout_templates_template_id",
                        column: x => x.template_id,
                        principalTable: "workout_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "training_plan_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    semana = table.Column<int>(type: "integer", nullable: false),
                    dia_semana = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ordem = table.Column<int>(type: "integer", nullable: false),
                    template_id = table.Column<Guid>(type: "uuid", nullable: true),
                    modalidade = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    descricao = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    estrutura = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_training_plan_items", x => x.id);
                    table.ForeignKey(
                        name: "fk_training_plan_items_training_plans_plan_id",
                        column: x => x.plan_id,
                        principalTable: "training_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_training_plan_items_workout_templates_template_id",
                        column: x => x.template_id,
                        principalTable: "workout_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "scheduled_workouts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coach_id = table.Column<Guid>(type: "uuid", nullable: false),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    ordem = table.Column<int>(type: "integer", nullable: false),
                    template_id = table.Column<Guid>(type: "uuid", nullable: true),
                    plan_assignment_id = table.Column<Guid>(type: "uuid", nullable: true),
                    assignment_batch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    modalidade = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    descricao = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    estrutura = table.Column<string>(type: "jsonb", nullable: false),
                    customizado = table.Column<bool>(type: "boolean", nullable: false),
                    nota_do_treinador = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scheduled_workouts", x => x.id);
                    table.ForeignKey(
                        name: "fk_scheduled_workouts_assignment_batches_assignment_batch_id",
                        column: x => x.assignment_batch_id,
                        principalTable: "assignment_batches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_scheduled_workouts_plan_assignments_plan_assignment_id",
                        column: x => x.plan_assignment_id,
                        principalTable: "plan_assignments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_scheduled_workouts_users_athlete_id",
                        column: x => x.athlete_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_scheduled_workouts_users_coach_id",
                        column: x => x.coach_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_scheduled_workouts_workout_templates_template_id",
                        column: x => x.template_id,
                        principalTable: "workout_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "coach_reviews",
                columns: table => new
                {
                    scheduled_workout_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coach_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nota = table.Column<int>(type: "integer", nullable: false),
                    comentario_avaliacao = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_coach_reviews", x => x.scheduled_workout_id);
                    table.CheckConstraint("ck_coach_reviews_nota", "nota BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "fk_coach_reviews_scheduled_workouts_scheduled_workout_id",
                        column: x => x.scheduled_workout_id,
                        principalTable: "scheduled_workouts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_coach_reviews_users_coach_id",
                        column: x => x.coach_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "workout_comments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    scheduled_workout_id = table.Column<Guid>(type: "uuid", nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    texto = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    editado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_workout_comments", x => x.id);
                    table.ForeignKey(
                        name: "fk_workout_comments_scheduled_workouts_scheduled_workout_id",
                        column: x => x.scheduled_workout_id,
                        principalTable: "scheduled_workouts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_workout_comments_users_autor_id",
                        column: x => x.autor_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "workout_executions",
                columns: table => new
                {
                    scheduled_workout_id = table.Column<Guid>(type: "uuid", nullable: false),
                    concluido_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    distancia_real_m = table.Column<int>(type: "integer", nullable: true),
                    duracao_real_seg = table.Column<int>(type: "integer", nullable: true),
                    pace_medio_seg_km = table.Column<int>(type: "integer", nullable: true),
                    fc_media = table.Column<int>(type: "integer", nullable: true),
                    rpe = table.Column<int>(type: "integer", nullable: false),
                    sensacao = table.Column<int>(type: "integer", nullable: false),
                    teve_dor = table.Column<bool>(type: "boolean", nullable: false),
                    dor_local = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    dor_intensidade = table.Column<int>(type: "integer", nullable: true),
                    comentario = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    carga_srpe = table.Column<int>(type: "integer", nullable: false),
                    metricas_especificas = table.Column<string>(type: "jsonb", nullable: false),
                    link_atividade_externa = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    fonte_dados = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_workout_executions", x => x.scheduled_workout_id);
                    table.CheckConstraint("ck_workout_executions_dor", "dor_intensidade IS NULL OR dor_intensidade BETWEEN 0 AND 10");
                    table.CheckConstraint("ck_workout_executions_rpe", "rpe BETWEEN 0 AND 10");
                    table.CheckConstraint("ck_workout_executions_sensacao", "sensacao BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "fk_workout_executions_scheduled_workouts_scheduled_workout_id",
                        column: x => x.scheduled_workout_id,
                        principalTable: "scheduled_workouts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "workout_photos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    scheduled_workout_id = table.Column<Guid>(type: "uuid", nullable: false),
                    uploaded_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    chave_arquivo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    chave_miniatura = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    largura = table.Column<int>(type: "integer", nullable: false),
                    altura = table.Column<int>(type: "integer", nullable: false),
                    tamanho_bytes = table.Column<long>(type: "bigint", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_workout_photos", x => x.id);
                    table.ForeignKey(
                        name: "fk_workout_photos_scheduled_workouts_scheduled_workout_id",
                        column: x => x.scheduled_workout_id,
                        principalTable: "scheduled_workouts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_workout_photos_users_uploaded_by_id",
                        column: x => x.uploaded_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "roles",
                columns: new[] { "id", "concurrency_stamp", "name", "normalized_name" },
                values: new object[,]
                {
                    { new Guid("0193f000-0000-7000-8000-000000000001"), "athlete", "Athlete", "ATHLETE" },
                    { new Guid("0193f000-0000-7000-8000-000000000002"), "coach", "Coach", "COACH" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_assignment_batches_coach_id_criado_em",
                table: "assignment_batches",
                columns: new[] { "coach_id", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "ix_assignment_batches_template_id",
                table: "assignment_batches",
                column: "template_id");

            migrationBuilder.CreateIndex(
                name: "ix_athlete_goals_athlete_id_data",
                table: "athlete_goals",
                columns: new[] { "athlete_id", "data" });

            migrationBuilder.CreateIndex(
                name: "ix_athlete_goals_criado_por_id",
                table: "athlete_goals",
                column: "criado_por_id");

            migrationBuilder.CreateIndex(
                name: "ix_athlete_group_members_athlete_id",
                table: "athlete_group_members",
                column: "athlete_id");

            migrationBuilder.CreateIndex(
                name: "ix_athlete_groups_coach_id",
                table: "athlete_groups",
                column: "coach_id");

            migrationBuilder.CreateIndex(
                name: "ix_athlete_zones_atualizado_por_id",
                table: "athlete_zones",
                column: "atualizado_por_id");

            migrationBuilder.CreateIndex(
                name: "ix_coach_profiles_codigo_convite",
                table: "coach_profiles",
                column: "codigo_convite",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_coach_reviews_coach_id",
                table: "coach_reviews",
                column: "coach_id");

            migrationBuilder.CreateIndex(
                name: "ix_coaching_relationships_coach_id_status",
                table: "coaching_relationships",
                columns: new[] { "coach_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_coaching_relationships_par_aberto",
                table: "coaching_relationships",
                columns: new[] { "athlete_id", "coach_id" },
                unique: true,
                filter: "status IN ('Pending', 'Active')");

            migrationBuilder.CreateIndex(
                name: "ix_load_alerts_athlete_id",
                table: "load_alerts",
                column: "athlete_id");

            migrationBuilder.CreateIndex(
                name: "ix_load_alerts_coach_id_resolvido_em",
                table: "load_alerts",
                columns: new[] { "coach_id", "resolvido_em" });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_user_id_lida_em_criado_em",
                table: "notifications",
                columns: new[] { "user_id", "lida_em", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "ix_plan_assignments_athlete_id",
                table: "plan_assignments",
                column: "athlete_id");

            migrationBuilder.CreateIndex(
                name: "ix_plan_assignments_coach_id",
                table: "plan_assignments",
                column: "coach_id");

            migrationBuilder.CreateIndex(
                name: "ix_plan_assignments_plan_id",
                table: "plan_assignments",
                column: "plan_id");

            migrationBuilder.CreateIndex(
                name: "ix_push_subscriptions_endpoint",
                table: "push_subscriptions",
                column: "endpoint",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_push_subscriptions_user_id",
                table: "push_subscriptions",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_role_claims_role_id",
                table: "role_claims",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "roles",
                column: "normalized_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_workouts_assignment_batch_id",
                table: "scheduled_workouts",
                column: "assignment_batch_id");

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_workouts_athlete_id_data",
                table: "scheduled_workouts",
                columns: new[] { "athlete_id", "data" });

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_workouts_coach_id_data",
                table: "scheduled_workouts",
                columns: new[] { "coach_id", "data" });

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_workouts_plan_assignment_id",
                table: "scheduled_workouts",
                column: "plan_assignment_id");

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_workouts_template_id",
                table: "scheduled_workouts",
                column: "template_id");

            migrationBuilder.CreateIndex(
                name: "ix_training_plan_items_plan_id_semana_dia_semana_ordem",
                table: "training_plan_items",
                columns: new[] { "plan_id", "semana", "dia_semana", "ordem" });

            migrationBuilder.CreateIndex(
                name: "ix_training_plan_items_template_id",
                table: "training_plan_items",
                column: "template_id");

            migrationBuilder.CreateIndex(
                name: "ix_training_plans_coach_id_arquivado",
                table: "training_plans",
                columns: new[] { "coach_id", "arquivado" });

            migrationBuilder.CreateIndex(
                name: "ix_user_claims_user_id",
                table: "user_claims",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_logins_user_id",
                table: "user_logins",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_roles_role_id",
                table: "user_roles",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "users",
                column: "normalized_email");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "users",
                column: "normalized_user_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_workout_comments_autor_id",
                table: "workout_comments",
                column: "autor_id");

            migrationBuilder.CreateIndex(
                name: "ix_workout_comments_scheduled_workout_id_criado_em",
                table: "workout_comments",
                columns: new[] { "scheduled_workout_id", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "ix_workout_photos_scheduled_workout_id",
                table: "workout_photos",
                column: "scheduled_workout_id");

            migrationBuilder.CreateIndex(
                name: "ix_workout_photos_uploaded_by_id",
                table: "workout_photos",
                column: "uploaded_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_workout_templates_coach_id_arquivado",
                table: "workout_templates",
                columns: new[] { "coach_id", "arquivado" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "athlete_goals");

            migrationBuilder.DropTable(
                name: "athlete_group_members");

            migrationBuilder.DropTable(
                name: "athlete_profiles");

            migrationBuilder.DropTable(
                name: "athlete_zones");

            migrationBuilder.DropTable(
                name: "coach_profiles");

            migrationBuilder.DropTable(
                name: "coach_reviews");

            migrationBuilder.DropTable(
                name: "coaching_relationships");

            migrationBuilder.DropTable(
                name: "data_protection_keys");

            migrationBuilder.DropTable(
                name: "load_alerts");

            migrationBuilder.DropTable(
                name: "notifications");

            migrationBuilder.DropTable(
                name: "push_subscriptions");

            migrationBuilder.DropTable(
                name: "role_claims");

            migrationBuilder.DropTable(
                name: "training_plan_items");

            migrationBuilder.DropTable(
                name: "user_claims");

            migrationBuilder.DropTable(
                name: "user_logins");

            migrationBuilder.DropTable(
                name: "user_roles");

            migrationBuilder.DropTable(
                name: "user_tokens");

            migrationBuilder.DropTable(
                name: "workout_comments");

            migrationBuilder.DropTable(
                name: "workout_executions");

            migrationBuilder.DropTable(
                name: "workout_photos");

            migrationBuilder.DropTable(
                name: "athlete_groups");

            migrationBuilder.DropTable(
                name: "roles");

            migrationBuilder.DropTable(
                name: "scheduled_workouts");

            migrationBuilder.DropTable(
                name: "assignment_batches");

            migrationBuilder.DropTable(
                name: "plan_assignments");

            migrationBuilder.DropTable(
                name: "workout_templates");

            migrationBuilder.DropTable(
                name: "training_plans");

            migrationBuilder.DropTable(
                name: "users");
        }
    }
}
