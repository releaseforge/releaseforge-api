using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using ReleaseForge.Api.Auth;
using ReleaseForge.Api.Middleware;
using ReleaseForge.Application;
using ReleaseForge.Infrastructure;
using ReleaseForge.Infrastructure.Identity;
using ReleaseForge.Infrastructure.Persistence;
using ReleaseForge.Infrastructure.Seeding;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection(JwtSettings.SectionName));

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddOpenApi();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy => policy
        .SetIsOriginAllowed(origin =>
            Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
            (uri.Host == "localhost" || uri.Host == "127.0.0.1"))
        .AllowAnyHeader()
        .AllowAnyMethod());
});

builder.Services.AddScoped<TokenService>();

// Passkeys: require a discoverable credential checked by the device biometric or PIN.
builder.Services.Configure<IdentityPasskeyOptions>(options =>
{
    options.UserVerificationRequirement = "required";
    options.ResidentKeyRequirement = "required";

    var serverDomain = builder.Configuration["Passkeys:ServerDomain"];
    if (!string.IsNullOrWhiteSpace(serverDomain))
        options.ServerDomain = serverDomain;
});

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
    ?? throw new InvalidOperationException("JWT settings are not configured");

if (jwtSettings.Secret.Length < JwtSettings.MinimumSecretLength)
    throw new InvalidOperationException(
        $"JWT secret must be at least {JwtSettings.MinimumSecretLength} characters long.");

if (!builder.Environment.IsDevelopment() && jwtSettings.Secret == JwtSettings.DevelopmentSecret)
    throw new InvalidOperationException(
        "Set a unique JWT secret (Jwt:Secret or the Jwt__Secret environment variable) outside development.");

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret))
        };
    });

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var isDevelopment = app.Environment.IsDevelopment();

    await IdentitySeeder.SeedAsync(scope.ServiceProvider, isDevelopment);

    if (isDevelopment)
        await FailedDeploymentSeeder.SeedAsync(scope.ServiceProvider);

    // Idempotent hardening backfill for rows written before current ingestion rules.
    await scope.ServiceProvider.GetRequiredService<ContentBackfillService>().RunAsync();
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseCors();
app.UseAuthorization();

app.MapControllers();

app.Run();
