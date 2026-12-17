using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using PulseComm.Api.Auth;
using PulseComm.Api.Data;
using PulseComm.Api.Domain;
using PulseComm.Api.Endpoints;
using RabbitMQ.Client;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

var pgConnStr = builder.Configuration.GetConnectionString("Postgres")
    ?? "Host=localhost;Port=5432;Database=pulsecomm;Username=pulsecomm;Password=pulsecomm_dev";
var redisConnStr = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
var rabbitHost = builder.Configuration["RabbitMq:Host"] ?? "localhost";

builder.Services.AddDbContext<PulseCommDbContext>(options =>
    options.UseNpgsql(pgConnStr));

builder.Services.AddScoped<PasswordHasher<User>>();
builder.Services.AddScoped<JwtTokenService>();

var jwtSecret = builder.Configuration["Jwt:Secret"]
    ?? "super-secret-dev-key-change-in-production-min-32-chars";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "PulseComm";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "PulseCommClient";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors("FrontendPolicy");
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapPulseCommEndpoints();

app.MapGet("/api/health", async (CancellationToken ct) =>
{
    var postgresOk = false;
    var redisOk = false;
    var rabbitOk = false;

    try
    {
        await using var conn = new NpgsqlConnection(pgConnStr);
        await conn.OpenAsync(ct);
        postgresOk = true;
    }
    catch
    {
        // Отразим в статусе ниже
    }

    try
    {
        using var redis = await ConnectionMultiplexer.ConnectAsync(redisConnStr);
        redisOk = redis.IsConnected;
    }
    catch
    {
        // Отразим в статусе ниже
    }

    try
    {
        var factory = new ConnectionFactory { HostName = rabbitHost };
        await using var rabbitConn = await factory.CreateConnectionAsync(ct);
        rabbitOk = rabbitConn.IsOpen;
    }
    catch
    {
        // Отразим в статусе ниже
    }

    var allHealthy = postgresOk && redisOk && rabbitOk;
    var payload = new
    {
        status = allHealthy ? "Healthy" : "Degraded",
        timestampUtc = DateTime.UtcNow,
        services = new
        {
            postgres = postgresOk,
            redis = redisOk,
            rabbitmq = rabbitOk
        }
    };

    return allHealthy
        ? Results.Ok(payload)
        : Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable);
});

app.Run();