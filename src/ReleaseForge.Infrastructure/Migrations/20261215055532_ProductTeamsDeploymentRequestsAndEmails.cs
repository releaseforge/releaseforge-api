using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReleaseForge.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ProductTeamsDeploymentRequestsAndEmails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "deployment_requests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReleaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceIds = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    DeploymentType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Technologies = table.Column<List<string>>(type: "text[]", nullable: false),
                    PreflightChecks = table.Column<List<string>>(type: "text[]", nullable: false),
                    NotesHtml = table.Column<string>(type: "text", nullable: false),
                    DevOpsOwnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    ApproverIds = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    NotifyUserIds = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    RequestedById = table.Column<Guid>(type: "uuid", nullable: false),
                    ScheduledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DecidedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DecidedById = table.Column<Guid>(type: "uuid", nullable: true),
                    DecisionNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Contributors = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_deployment_requests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "emails",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: true),
                    To = table.Column<List<string>>(type: "text[]", nullable: false),
                    Cc = table.Column<List<string>>(type: "text[]", nullable: false),
                    Subject = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Html = table.Column<string>(type: "text", nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_emails", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "product_members",
                columns: table => new
                {
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_members", x => new { x.ProductId, x.UserId });
                    table.ForeignKey(
                        name: "FK_product_members_products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "service_members",
                columns: table => new
                {
                    ServiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_service_members", x => new { x.ServiceId, x.UserId });
                    table.ForeignKey(
                        name: "FK_service_members_services_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_deployment_requests_ProductId",
                table: "deployment_requests",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_deployment_requests_ReleaseId",
                table: "deployment_requests",
                column: "ReleaseId");

            migrationBuilder.CreateIndex(
                name: "IX_emails_CreatedAt",
                table: "emails",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_emails_ProductId",
                table: "emails",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_product_members_UserId",
                table: "product_members",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_service_members_UserId",
                table: "service_members",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "deployment_requests");

            migrationBuilder.DropTable(
                name: "emails");

            migrationBuilder.DropTable(
                name: "product_members");

            migrationBuilder.DropTable(
                name: "service_members");
        }
    }
}
