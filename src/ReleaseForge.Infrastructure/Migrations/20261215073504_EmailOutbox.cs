using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReleaseForge.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EmailOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "email_outbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DeploymentTrackerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    UpdateSeq = table.Column<int>(type: "integer", nullable: true),
                    OrderKey = table.Column<int>(type: "integer", nullable: false),
                    ToEmails = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    CcEmails = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Subject = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    HtmlBody = table.Column<string>(type: "text", nullable: false),
                    MessageId = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    InReplyTo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    References = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    NextAttemptAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastError = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_email_outbox", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_email_outbox_DeploymentTrackerId_Kind",
                table: "email_outbox",
                columns: new[] { "DeploymentTrackerId", "Kind" },
                unique: true,
                filter: "\"Kind\" = 'Reminder'");

            migrationBuilder.CreateIndex(
                name: "IX_email_outbox_DeploymentTrackerId_Status_OrderKey",
                table: "email_outbox",
                columns: new[] { "DeploymentTrackerId", "Status", "OrderKey" });

            migrationBuilder.CreateIndex(
                name: "IX_email_outbox_Status_NextAttemptAtUtc",
                table: "email_outbox",
                columns: new[] { "Status", "NextAttemptAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "email_outbox");
        }
    }
}
