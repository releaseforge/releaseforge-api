using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReleaseForge.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDeploymentConcurrencyAndRequestLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The RowVersion properties map to PostgreSQL's built-in xmin system column, so
            // they are recorded in the model snapshot but deliberately have no DDL here.

            migrationBuilder.AddColumn<Guid>(
                name: "DeploymentRequestId",
                table: "deployments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_deployments_DeploymentRequestId_ServiceId",
                table: "deployments",
                columns: new[] { "DeploymentRequestId", "ServiceId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_deployments_deployment_requests_DeploymentRequestId",
                table: "deployments",
                column: "DeploymentRequestId",
                principalTable: "deployment_requests",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_deployments_deployment_requests_DeploymentRequestId",
                table: "deployments");

            migrationBuilder.DropIndex(
                name: "IX_deployments_DeploymentRequestId_ServiceId",
                table: "deployments");

            migrationBuilder.DropColumn(
                name: "DeploymentRequestId",
                table: "deployments");
        }
    }
}
