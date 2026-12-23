using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReleaseForge.Infrastructure.Migrations
{
    /// <summary>
    /// Projects become Products. Each product keeps its repository and pipelines
    /// on one auto-created Service, and every existing release and deployment is
    /// linked to that service with its version.
    /// </summary>
    public partial class ProductServiceHierarchy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "projects" RENAME TO "products";
                ALTER TABLE "products" ADD COLUMN "DevOpsOwnerId" uuid NULL;

                ALTER TABLE "environments" RENAME COLUMN "ProjectId" TO "ProductId";
                ALTER TABLE "releases" RENAME COLUMN "ProjectId" TO "ProductId";
                """);

            migrationBuilder.Sql("""
                CREATE TABLE "services" (
                    "Id" uuid NOT NULL,
                    "ProductId" uuid NOT NULL,
                    "Name" character varying(100) NOT NULL,
                    "Slug" character varying(100) NOT NULL,
                    "Kind" character varying(20) NOT NULL,
                    "Description" character varying(500) NULL,
                    "RepositoryUrl" character varying(500) NULL,
                    "DefaultBranch" character varying(100) NULL,
                    "Path" character varying(200) NULL,
                    "DevOpsOwnerId" uuid NULL,
                    "CreatedAt" timestamp with time zone NOT NULL,
                    "UpdatedAt" timestamp with time zone NULL,
                    CONSTRAINT "PK_services" PRIMARY KEY ("Id"),
                    CONSTRAINT "FK_services_products_ProductId" FOREIGN KEY ("ProductId")
                        REFERENCES "products" ("Id") ON DELETE CASCADE
                );

                INSERT INTO "services" (
                    "Id", "ProductId", "Name", "Slug", "Kind", "Description",
                    "RepositoryUrl", "DefaultBranch", "Path", "DevOpsOwnerId", "CreatedAt", "UpdatedAt")
                SELECT
                    gen_random_uuid(), p."Id", p."Slug", p."Slug", 'Other', p."Description",
                    NULL, NULL, NULL, NULL, p."CreatedAt", p."UpdatedAt"
                FROM "products" p;
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "pipelines" ADD COLUMN "ServiceId" uuid NULL;

                UPDATE "pipelines" pl
                SET "ServiceId" = s."Id"
                FROM "services" s
                WHERE s."ProductId" = pl."ProjectId";

                ALTER TABLE "pipelines" ALTER COLUMN "ServiceId" SET NOT NULL;
                ALTER TABLE "pipelines" DROP CONSTRAINT "FK_pipelines_projects_ProjectId";
                ALTER TABLE "pipelines" DROP COLUMN "ProjectId";
                ALTER TABLE "pipelines" ADD CONSTRAINT "FK_pipelines_services_ServiceId"
                    FOREIGN KEY ("ServiceId") REFERENCES "services" ("Id") ON DELETE CASCADE;
                """);

            migrationBuilder.Sql("""
                CREATE TABLE "release_items" (
                    "ReleaseId" uuid NOT NULL,
                    "ServiceId" uuid NOT NULL,
                    "ServiceVersion" character varying(50) NOT NULL,
                    CONSTRAINT "PK_release_items" PRIMARY KEY ("ReleaseId", "ServiceId"),
                    CONSTRAINT "FK_release_items_releases_ReleaseId" FOREIGN KEY ("ReleaseId")
                        REFERENCES "releases" ("Id") ON DELETE CASCADE,
                    CONSTRAINT "FK_release_items_services_ServiceId" FOREIGN KEY ("ServiceId")
                        REFERENCES "services" ("Id") ON DELETE CASCADE
                );

                INSERT INTO "release_items" ("ReleaseId", "ServiceId", "ServiceVersion")
                SELECT r."Id", s."Id", r."Version"
                FROM "releases" r
                JOIN "services" s ON s."ProductId" = r."ProductId";
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "deployments" ADD COLUMN "ServiceId" uuid NULL;
                ALTER TABLE "deployments" ADD COLUMN "Version" character varying(50) NULL;

                UPDATE "deployments" d
                SET "ServiceId" = s."Id", "Version" = r."Version"
                FROM "releases" r
                JOIN "services" s ON s."ProductId" = r."ProductId"
                WHERE r."Id" = d."ReleaseId";

                ALTER TABLE "deployments" ALTER COLUMN "ServiceId" SET NOT NULL;
                ALTER TABLE "deployments" ALTER COLUMN "Version" SET NOT NULL;

                ALTER TABLE "deployments" DROP CONSTRAINT "FK_deployments_releases_ReleaseId";
                ALTER TABLE "deployments" ALTER COLUMN "ReleaseId" DROP NOT NULL;
                ALTER TABLE "deployments" ADD CONSTRAINT "FK_deployments_releases_ReleaseId"
                    FOREIGN KEY ("ReleaseId") REFERENCES "releases" ("Id") ON DELETE SET NULL;
                ALTER TABLE "deployments" ADD CONSTRAINT "FK_deployments_services_ServiceId"
                    FOREIGN KEY ("ServiceId") REFERENCES "services" ("Id") ON DELETE CASCADE;
                ALTER TABLE "deployments" ADD CONSTRAINT "FK_deployments_environments_EnvironmentId"
                    FOREIGN KEY ("EnvironmentId") REFERENCES "environments" ("Id") ON DELETE CASCADE;
                """);

            migrationBuilder.Sql("""
                ALTER INDEX "IX_projects_Slug" RENAME TO "IX_products_Slug";
                ALTER TABLE "environments" RENAME CONSTRAINT "FK_environments_projects_ProjectId"
                    TO "FK_environments_products_ProductId";
                ALTER TABLE "releases" RENAME CONSTRAINT "FK_releases_projects_ProjectId"
                    TO "FK_releases_products_ProductId";

                DROP INDEX "IX_environments_ProjectId";
                DROP INDEX "IX_releases_ProjectId";

                CREATE UNIQUE INDEX "IX_environments_ProductId_Slug" ON "environments" ("ProductId", "Slug");
                CREATE UNIQUE INDEX "IX_releases_ProductId_Version" ON "releases" ("ProductId", "Version");
                CREATE UNIQUE INDEX "IX_services_ProductId_Slug" ON "services" ("ProductId", "Slug");
                CREATE INDEX "IX_release_items_ServiceId" ON "release_items" ("ServiceId");
                CREATE INDEX "IX_deployments_ServiceId" ON "deployments" ("ServiceId");
                CREATE INDEX "IX_deployments_EnvironmentId" ON "deployments" ("EnvironmentId");
                CREATE INDEX "IX_pipelines_ServiceId" ON "pipelines" ("ServiceId");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TABLE "release_items";

                ALTER TABLE "deployments" DROP CONSTRAINT "FK_deployments_environments_EnvironmentId";
                ALTER TABLE "deployments" DROP CONSTRAINT "FK_deployments_services_ServiceId";
                ALTER TABLE "deployments" DROP CONSTRAINT "FK_deployments_releases_ReleaseId";
                DROP INDEX "IX_deployments_ServiceId";
                DROP INDEX "IX_deployments_EnvironmentId";
                ALTER TABLE "deployments" DROP COLUMN "Version";
                ALTER TABLE "deployments" DROP COLUMN "ServiceId";
                ALTER TABLE "deployments" ALTER COLUMN "ReleaseId" SET NOT NULL;
                ALTER TABLE "deployments" ADD CONSTRAINT "FK_deployments_releases_ReleaseId"
                    FOREIGN KEY ("ReleaseId") REFERENCES "releases" ("Id") ON DELETE CASCADE;

                ALTER TABLE "pipelines" DROP CONSTRAINT "FK_pipelines_services_ServiceId";
                ALTER TABLE "pipelines" ADD COLUMN "ProjectId" uuid NULL;
                UPDATE "pipelines" pl
                SET "ProjectId" = s."ProductId"
                FROM "services" s
                WHERE s."Id" = pl."ServiceId";
                ALTER TABLE "pipelines" ALTER COLUMN "ProjectId" SET NOT NULL;
                ALTER TABLE "pipelines" DROP COLUMN "ServiceId";

                DROP TABLE "services";

                DROP INDEX "IX_releases_ProductId_Version";
                ALTER TABLE "releases" RENAME CONSTRAINT "FK_releases_products_ProductId"
                    TO "FK_releases_projects_ProjectId";
                ALTER TABLE "releases" RENAME COLUMN "ProductId" TO "ProjectId";
                CREATE INDEX "IX_releases_ProjectId" ON "releases" ("ProjectId");

                DROP INDEX "IX_environments_ProductId_Slug";
                ALTER TABLE "environments" RENAME CONSTRAINT "FK_environments_products_ProductId"
                    TO "FK_environments_projects_ProjectId";
                ALTER TABLE "environments" RENAME COLUMN "ProductId" TO "ProjectId";
                CREATE INDEX "IX_environments_ProjectId" ON "environments" ("ProjectId");

                ALTER TABLE "products" DROP COLUMN "DevOpsOwnerId";
                ALTER TABLE "products" RENAME TO "projects";
                ALTER INDEX "IX_products_Slug" RENAME TO "IX_projects_Slug";

                ALTER TABLE "pipelines" ADD CONSTRAINT "FK_pipelines_projects_ProjectId"
                    FOREIGN KEY ("ProjectId") REFERENCES "projects" ("Id") ON DELETE CASCADE;
                CREATE INDEX "IX_pipelines_ProjectId" ON "pipelines" ("ProjectId");
                """);
        }
    }
}
