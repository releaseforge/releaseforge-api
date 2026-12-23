using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;
using ReleaseForge.Infrastructure.Persistence;

namespace ReleaseForge.Infrastructure.Seeding;

/// <summary>
/// Development seed: one failed deployment of <c>ironfleet-api</c> with a real
/// Postgres "42P07 relation already exists" migration log. Safe to run on every start.
/// </summary>
public static class FailedDeploymentSeeder
{
    public const string ProductName = "Ironfleet";
    public const string ServiceName = "ironfleet-api";
    public const string EnvironmentName = "production";

    public const string MigrationLog = """
        $ dotnet ef database update --project src/Ironfleet.Api
        Build started...
        Build succeeded.
        info: Microsoft.EntityFrameworkCore.Migrations[20402]
              Applying migration '20261118103000_AddOrders'.
        info: Microsoft.EntityFrameworkCore.Database.Command[20101]
              Executed DbCommand (12ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
              CREATE TABLE "orders" (
                  "id" uuid NOT NULL,
                  "customer_id" uuid NOT NULL,
                  CONSTRAINT "PK_orders" PRIMARY KEY ("id")
              );
        info: Microsoft.EntityFrameworkCore.Database.Command[20101]
              Executed DbCommand (9ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
              CREATE INDEX "IX_orders_customer_id" ON "orders" ("customer_id");
        info: Microsoft.EntityFrameworkCore.Database.Command[20101]
              Executed DbCommand (11ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
              CREATE TABLE "order_items" (
                  "id" uuid NOT NULL,
                  "order_id" uuid NOT NULL,
                  "quantity" integer NOT NULL,
                  CONSTRAINT "PK_order_items" PRIMARY KEY ("id")
              );
        fail: Microsoft.EntityFrameworkCore.Database.Command[20101]
              Executed DbCommand (11ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
              CREATE TABLE "order_items" (
                  "id" uuid NOT NULL,
                  "order_id" uuid NOT NULL,
                  "quantity" integer NOT NULL,
                  CONSTRAINT "PK_order_items" PRIMARY KEY ("id")
              );
        Npgsql.PostgresException (0x80004005): 42P07: relation "order_items" already exists
           at Npgsql.Internal.NpgsqlConnector.ReadMessageLong(Boolean async, DataRowLoadingMode dataRowLoadingMode, Boolean readingNotifications, Boolean isReadingPrependedMessages, Boolean isSchemaOnly, Boolean isAsync, Boolean isRead, Boolean isFinal, NpgsqlTimeout timeout, Boolean asyncClose)
           at Microsoft.EntityFrameworkCore.Migrations.MigrationCommandExecutor.ExecuteNonQuery(IReadOnlyList`1 command, IRelationalConnection connection, CancellationToken cancellationToken)
           at Microsoft.EntityFrameworkCore.Migrations.MigrationCommandExecutor.ExecuteNonQuery(IReadOnlyList`1 command, IRelationalConnection connection, CancellationToken cancellationToken)
        Connection string used: Host=db-prod.internal;Database=ironfleet;Username=ironfleet;Password=s3cr3t-prod
        Deployment failed.
        """;

    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var context = services.GetRequiredService<AppDbContext>();

        if (await context.Products.AnyAsync(p => p.Name == ProductName, cancellationToken))
            return;

        var product = new Product(ProductName, "Seeded product with a failed deployment for the AI triage.");
        var service = product.CreateService(
            ServiceName,
            ServiceKind.Api,
            "Fleet management API.",
            "https://github.com/ironfleet/ironfleet-api",
            "main",
            "src",
            null);
        var environment = product.CreateEnvironment(EnvironmentName);

        var deployment = new Deployment(service.Id, null, environment.Id, "2.4.1");
        deployment.Start();
        deployment.Fail();
        deployment.SetLog(MigrationLog);

        context.Products.Add(product);
        context.Deployments.Add(deployment);
        await context.SaveChangesAsync(cancellationToken);
    }
}
