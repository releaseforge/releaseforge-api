using ReleaseForge.Application.Deployments.Triage;
using ReleaseForge.Domain.Common;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Tests;

public class SecretRedactionTests
{
    [Fact]
    public void Redact_MasksConnectionStringPasswords()
    {
        var line = "Connection string used: Host=db;Username=app;Password=s3cr3t;";

        var redacted = LogPreparation.Redact(line);

        Assert.DoesNotContain("s3cr3t", redacted);
        Assert.Equal("Connection string used: Host=db;Username=app;Password=***;", redacted);
    }

    [Fact]
    public void Redact_MasksPwdAssignments()
    {
        var redacted = LogPreparation.Redact("Server=db;Pwd=hunter2;");

        Assert.DoesNotContain("hunter2", redacted);
        Assert.Contains("Pwd=***", redacted);
    }

    [Theory]
    [InlineData("Authorization: Bearer abc123.def456")]
    [InlineData("token=abc123")]
    [InlineData("api_key: abc123")]
    [InlineData("API-KEY=abc123")]
    [InlineData("clientSecret=abc123")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.dBjftJeZ4CVPmB92K27uhbUJU1p1r_wW1gFWFOEjXk")]
    public void Redact_RemovesTheSecretValue(string line)
    {
        var redacted = LogPreparation.Redact(line);

        Assert.DoesNotContain("abc123", redacted);
    }

    [Theory]
    [InlineData("-----BEGIN RSA PRIVATE KEY-----\nMIIEowIBAAKCAQEA1234\n-----END RSA PRIVATE KEY-----", "MIIEowIBAAKCAQEA1234")]
    [InlineData("-----BEGIN PRIVATE KEY-----\nMIIEvQIBADANBgkq\n-----END PRIVATE KEY-----", "MIIEvQIBADANBgkq")]
    [InlineData("DefaultEndpointsProtocol=https;AccountName=prod;AccountKey=c2VjcmV0a2V5MTIzNDU2Nzg5MA==;EndpointSuffix=core.windows.net", "c2VjcmV0a2V5MTIzNDU2Nzg5MA")]
    [InlineData("https://store.blob.core.windows.net/logs?sv=2023-01-01&sig=superSecretSignature123&se=2026-01-01", "superSecretSignature123")]
    [InlineData("Authorization: Basic dXNlcjpwYXNzd29yZA==", "dXNlcjpwYXNzd29yZA")]
    [InlineData("{\"client_secret\":\"s3cr3t-client\"}", "s3cr3t-client")]
    [InlineData("client_secret=s3cr3t-client", "s3cr3t-client")]
    [InlineData("token ghp_1234567890abcdefghijklmnopqrstuvwxyz", "1234567890abcdefghijklmnopqrstuvwxyz")]
    [InlineData("github_pat_11ABCDEFG0123456789_abcdefghijklmnopqrstuvwxyz", "11ABCDEFG0123456789_abcdefghijklmnopqrstuvwxyz")]
    [InlineData("AWS_ACCESS_KEY_ID=AKIAIOSFODNN7EXAMPLE", "IOSFODNN7EXAMPLE")]
    public void Redact_MasksExtendedCredentialShapes(string line, string secret)
    {
        var redacted = SecretRedactor.Redact(line);

        Assert.DoesNotContain(secret, redacted);
        Assert.Contains("***", redacted);
    }

    [Fact]
    public void Redact_IsIdempotent()
    {
        var input =
            "-----BEGIN PRIVATE KEY-----\nMIIEvQIBADAN\n-----END PRIVATE KEY-----\n" +
            "Authorization: Basic dXNlcjpwYXNz\n" +
            "AccountKey=c2VjcmV0a2V5==;sig=abc123\n" +
            "client_secret=s3cr3t ghp_1234567890abcdefghijklmnopqrstuvwxyz AKIAIOSFODNN7EXAMPLE\n" +
            "token=abc123 password=hunter2 postgres://app:topsecret@db.internal:5432/db\n" +
            "Authorization: Bearer abc.def";

        var once = SecretRedactor.Redact(input);
        var twice = SecretRedactor.Redact(once);

        Assert.Equal(once, twice);
    }

    [Fact]
    public void PrepareLines_RedactsBeforeTheLogIsUsed()
    {
        var log = "Connecting...\nPassword=topsecret\nDeployment failed.";

        var lines = LogPreparation.PrepareLines(log);

        Assert.Equal(new[] { "Connecting...", "Password=***", "Deployment failed." }, lines);
    }

    [Fact]
    public void SetLog_MasksSecretsBeforeTheDeploymentLogIsStored()
    {
        var deployment = new Deployment(Guid.NewGuid(), null, Guid.NewGuid(), "1.0.0");
        deployment.Start();
        deployment.Fail();

        deployment.SetLog(
            "Applying migration\n" +
            "Connection string used: Host=db;Username=app;Password=s3cr3t-prod\n" +
            "Authorization: Bearer abc123.def456\n" +
            "token=abc123\n" +
            "api_key: abc123\n" +
            "clientSecret=abc123\n" +
            "Deployment failed.");

        Assert.NotNull(deployment.LogText);
        Assert.DoesNotContain("s3cr3t-prod", deployment.LogText);
        Assert.DoesNotContain("abc123", deployment.LogText);
        Assert.Contains("Password=***", deployment.LogText);
        Assert.Contains("Bearer ***", deployment.LogText);
        Assert.Contains("token=***", deployment.LogText);
        Assert.Contains("api_key=***", deployment.LogText);
        Assert.Contains("clientSecret=***", deployment.LogText);
        Assert.Contains("Deployment failed.", deployment.LogText);
    }

    [Fact]
    public void SetLog_MasksPasswordsTokensAndConnectionStrings()
    {
        var deployment = new Deployment(Guid.NewGuid(), null, Guid.NewGuid(), "1.0.0");

        deployment.SetLog(
            "Server=db;Pwd=hunter2;\n" +
            "refresh_token=very-secret-value\n" +
            "postgres://app:topsecret@db.internal:5432/releaseforge");

        Assert.DoesNotContain("hunter2", deployment.LogText);
        Assert.DoesNotContain("very-secret-value", deployment.LogText);
        Assert.DoesNotContain("topsecret", deployment.LogText);
        Assert.Contains("postgres://app:***@db.internal", deployment.LogText);
    }
}
