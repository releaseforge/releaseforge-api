using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReleaseForge.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DeploymentTracker : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "deployment_trackers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "text", nullable: true),
                    Environment = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ScheduledAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EndedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ThreadRootMessageId = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_deployment_trackers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "deployment_tracker_recipients",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DeploymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    Type = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_deployment_tracker_recipients", x => x.Id);
                    table.ForeignKey(
                        name: "FK_deployment_tracker_recipients_deployment_trackers_Deploymen~",
                        column: x => x.DeploymentId,
                        principalTable: "deployment_trackers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "deployment_tracker_updates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DeploymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Seq = table.Column<int>(type: "integer", nullable: false),
                    TimeUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    UpdatedByRole = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Component = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Summary = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    DetailsHtml = table.Column<string>(type: "text", nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_deployment_tracker_updates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_deployment_tracker_updates_deployment_trackers_DeploymentId",
                        column: x => x.DeploymentId,
                        principalTable: "deployment_trackers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "deployment_tracker_attachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdateId = table.Column<Guid>(type: "uuid", nullable: true),
                    FileName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    UploadedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_deployment_tracker_attachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_deployment_tracker_attachments_deployment_tracker_updates_U~",
                        column: x => x.UpdateId,
                        principalTable: "deployment_tracker_updates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "deployment_tracker_update_versions",
                columns: table => new
                {
                    UpdateId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    SummaryOld = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    DetailsHtmlOld = table.Column<string>(type: "text", nullable: true),
                    NotesOld = table.Column<string>(type: "text", nullable: true),
                    EditedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    EditedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_deployment_tracker_update_versions", x => new { x.UpdateId, x.Version });
                    table.ForeignKey(
                        name: "FK_deployment_tracker_update_versions_deployment_tracker_updat~",
                        column: x => x.UpdateId,
                        principalTable: "deployment_tracker_updates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "deployment_tracker_attachment_contents",
                columns: table => new
                {
                    AttachmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Content = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_deployment_tracker_attachment_contents", x => x.AttachmentId);
                    table.ForeignKey(
                        name: "FK_deployment_tracker_attachment_contents_deployment_tracker_a~",
                        column: x => x.AttachmentId,
                        principalTable: "deployment_tracker_attachments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_deployment_tracker_attachments_IsDeleted",
                table: "deployment_tracker_attachments",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_deployment_tracker_attachments_UpdateId",
                table: "deployment_tracker_attachments",
                column: "UpdateId");

            migrationBuilder.CreateIndex(
                name: "IX_deployment_tracker_recipients_DeploymentId_Email",
                table: "deployment_tracker_recipients",
                columns: new[] { "DeploymentId", "Email" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_deployment_tracker_updates_DeploymentId_Seq",
                table: "deployment_tracker_updates",
                columns: new[] { "DeploymentId", "Seq" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_deployment_trackers_CreatedAt",
                table: "deployment_trackers",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_deployment_trackers_ScheduledAtUtc",
                table: "deployment_trackers",
                column: "ScheduledAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_deployment_trackers_Status",
                table: "deployment_trackers",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "deployment_tracker_attachment_contents");

            migrationBuilder.DropTable(
                name: "deployment_tracker_recipients");

            migrationBuilder.DropTable(
                name: "deployment_tracker_update_versions");

            migrationBuilder.DropTable(
                name: "deployment_tracker_attachments");

            migrationBuilder.DropTable(
                name: "deployment_tracker_updates");

            migrationBuilder.DropTable(
                name: "deployment_trackers");
        }
    }
}
