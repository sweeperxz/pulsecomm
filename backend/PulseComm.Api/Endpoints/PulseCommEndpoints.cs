using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PulseComm.Api.Auth;
using PulseComm.Api.Data;
using PulseComm.Api.Domain;

namespace PulseComm.Api.Endpoints;

public sealed record RegisterRequest(string Username, string Email, string Password);
public sealed record LoginRequest(string Email, string Password);
public sealed record AuthResponse(string Token, Guid UserId, string Username, string Email);

public sealed record CreateServerRequest(string Name);
public sealed record ServerDto(Guid Id, string Name, ServerRole Role);

public sealed record CreateChannelRequest(string Name, ChannelType Type = ChannelType.Text);
public sealed record ChannelDto(Guid Id, Guid ServerId, string Name, ChannelType Type);

public static class PulseCommEndpoints
{
    public static void MapPulseCommEndpoints(this WebApplication app)
    {
        var auth = app.MapGroup("/api/auth");

        auth.MapPost("/register", async (
            RegisterRequest req,
            PulseCommDbContext db,
            PasswordHasher<User> hasher,
            JwtTokenService jwt,
            CancellationToken ct) =>
        {
            var email = req.Email.Trim().ToLowerInvariant();
            var username = req.Username.Trim();

            if (string.IsNullOrWhiteSpace(username) || username.Length < 3)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["username"] = ["Имя пользователя должно быть не короче 3 символов."]
                });

            if (req.Password.Length < 6)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["password"] = ["Пароль должен быть не короче 6 символов."]
                });

            var exists = await db.Users
                .AnyAsync(u => u.Email == email || u.Username == username, ct);

            if (exists)
                return Results.Conflict(new { detail = "Пользователь с таким email или username уже существует." });

            var user = new User
            {
                Username = username,
                Email = email,
                PasswordHash = string.Empty
            };
            user.PasswordHash = hasher.HashPassword(user, req.Password);

            db.Users.Add(user);
            await db.SaveChangesAsync(ct);

            var token = jwt.GenerateToken(user);
            return Results.Created($"/api/auth/me", new AuthResponse(token, user.Id, user.Username, user.Email));
        });

        auth.MapPost("/login", async (
            LoginRequest req,
            PulseCommDbContext db,
            PasswordHasher<User> hasher,
            JwtTokenService jwt,
            CancellationToken ct) =>
        {
            var email = req.Email.Trim().ToLowerInvariant();
            var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);

            if (user is null)
                return Results.Unauthorized();

            var verify = hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password);
            if (verify == PasswordVerificationResult.Failed)
                return Results.Unauthorized();

            var token = jwt.GenerateToken(user);
            return Results.Ok(new AuthResponse(token, user.Id, user.Username, user.Email));
        });

        auth.MapGet("/me", async (
            ClaimsPrincipal principal,
            PulseCommDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var user = await db.Users
                .AsNoTracking()
                .Where(u => u.Id == userId.Value)
                .Select(u => new { u.Id, u.Username, u.Email })
                .FirstOrDefaultAsync(ct);

            return user is null ? Results.Unauthorized() : Results.Ok(user);
        }).RequireAuthorization();

        var servers = app.MapGroup("/api/servers").RequireAuthorization();

        servers.MapGet("/", async (
            ClaimsPrincipal principal,
            PulseCommDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var list = await db.ServerMembers
                .AsNoTracking()
                .Where(m => m.UserId == userId.Value)
                .Select(m => new ServerDto(m.ServerId, m.Server.Name, m.Role))
                .ToListAsync(ct);

            return Results.Ok(list);
        });

        servers.MapPost("/", async (
            CreateServerRequest req,
            ClaimsPrincipal principal,
            PulseCommDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var name = req.Name.Trim();
            if (string.IsNullOrWhiteSpace(name) || name.Length < 2)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["name"] = ["Название сервера должно быть не короче 2 символов."]
                });

            var server = new Server
            {
                Name = name,
                OwnerId = userId.Value,
                Members =
                [
                    new ServerMember { UserId = userId.Value, Role = ServerRole.Owner }
                ],
                Channels =
                [
                    new Channel { Name = "general", Type = ChannelType.Text }
                ]
            };

            db.Servers.Add(server);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/servers/{server.Id}", new ServerDto(server.Id, server.Name, ServerRole.Owner));
        });

        servers.MapGet("/{serverId:guid}/channels", async (
            Guid serverId,
            ClaimsPrincipal principal,
            PulseCommDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var isMember = await db.ServerMembers
                .AsNoTracking()
                .AnyAsync(m => m.ServerId == serverId && m.UserId == userId.Value, ct);

            if (!isMember) return Results.Forbid();

            var channels = await db.Channels
                .AsNoTracking()
                .Where(c => c.ServerId == serverId)
                .OrderBy(c => c.CreatedAtUtc)
                .Select(c => new ChannelDto(c.Id, c.ServerId, c.Name, c.Type))
                .ToListAsync(ct);

            return Results.Ok(channels);
        });

        servers.MapPost("/{serverId:guid}/channels", async (
            Guid serverId,
            CreateChannelRequest req,
            ClaimsPrincipal principal,
            PulseCommDbContext db,
            CancellationToken ct) =>
        {
            var userId = principal.GetUserId();
            if (userId is null) return Results.Unauthorized();

            var member = await db.ServerMembers
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.ServerId == serverId && m.UserId == userId.Value, ct);

            if (member is null) return Results.Forbid();
            if (member.Role < ServerRole.Admin)
                return Results.Forbid();

            var cleanName = req.Name.Trim().ToLowerInvariant().Replace(' ', '-');
            if (string.IsNullOrWhiteSpace(cleanName) || cleanName.Length < 2)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["name"] = ["Название канала должно быть не короче 2 символов."]
                });

            var channel = new Channel
            {
                ServerId = serverId,
                Name = cleanName,
                Type = req.Type
            };

            db.Channels.Add(channel);
            await db.SaveChangesAsync(ct);

            return Results.Created(
                $"/api/servers/{serverId}/channels/{channel.Id}",
                new ChannelDto(channel.Id, channel.ServerId, channel.Name, channel.Type));
        });
        
        var channelsGroup = app.MapGroup("/api/channels").RequireAuthorization();

channelsGroup.MapGet("/{channelId:guid}/messages", async (
    Guid channelId,
    DateTime? before,
    int limit,
    ClaimsPrincipal principal,
    PulseCommDbContext db,
    CancellationToken ct) =>
{
    var userId = principal.GetUserId();
    if (userId is null) return Results.Unauthorized();

    var pageSize = limit is <= 0 or > 100 ? 30 : limit;

    var hasAccess = await db.Channels
        .AsNoTracking()
        .Where(c => c.Id == channelId)
        .AnyAsync(c => c.Server.Members.Any(m => m.UserId == userId.Value), ct);

    if (!hasAccess) return Results.Forbid();

    var query = db.Messages
        .AsNoTracking()
        .Where(m => m.ChannelId == channelId);

    if (before.HasValue)
    {
        query = query.Where(m => m.CreatedAtUtc < before.Value);
    }

    var items = await query
        .OrderByDescending(m => m.CreatedAtUtc)
        .Take(pageSize)
        .Select(m => new MessageDto(
            m.Id,
            m.ChannelId,
            m.AuthorId,
            m.Author.Username,
            m.Content,
            m.CreatedAtUtc))
        .ToListAsync(ct);

    items.Reverse();
    return Results.Ok(items);
});

channelsGroup.MapPost("/{channelId:guid}/messages", async (
    Guid channelId,
    SendMessageRequest req,
    ClaimsPrincipal principal,
    PulseCommDbContext db,
    CancellationToken ct) =>
{
    var userId = principal.GetUserId();
    if (userId is null) return Results.Unauthorized();

    var channelInfo = await db.Channels
        .AsNoTracking()
        .Where(c => c.Id == channelId)
        .Select(c => new
        {
            c.Id,
            HasAccess = c.Server.Members.Any(m => m.UserId == userId.Value)
        })
        .FirstOrDefaultAsync(ct);

    if (channelInfo is null) return Results.NotFound();
    if (!channelInfo.HasAccess) return Results.Forbid();

    var content = req.Content.Trim();
    if (string.IsNullOrWhiteSpace(content) || content.Length > 2000)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["content"] = ["Сообщение должно быть длиной от 1 до 2000 символов."]
        });
    }

    var authorUsername = await db.Users
        .AsNoTracking()
        .Where(u => u.Id == userId.Value)
        .Select(u => u.Username)
        .FirstAsync(ct);

    var entity = new Message
    {
        ChannelId = channelId,
        AuthorId = userId.Value,
        Content = content
    };

    db.Messages.Add(entity);
    await db.SaveChangesAsync(ct);

    var dto = new MessageDto(
        entity.Id,
        entity.ChannelId,
        entity.AuthorId,
        authorUsername,
        entity.Content,
        entity.CreatedAtUtc);

    return Results.Created($"/api/channels/{channelId}/messages/{entity.Id}", dto);
});
    }

    private static Guid? GetUserId(this ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? principal.FindFirstValue("sub");
        return Guid.TryParse(raw, out var id) ? id : null;
    }
}

public sealed record SendMessageRequest(string Content);
public sealed record MessageDto(
    Guid Id,
    Guid ChannelId,
    Guid AuthorId,
    string AuthorUsername,
    string Content,
    DateTime CreatedAtUtc);