namespace PulseComm.Api.Domain;

public enum ServerRole
{
    Member = 0,
    Admin = 1,
    Owner = 2
}

public enum ChannelType
{
    Text = 0,
    Voice = 1
}

public sealed class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Username { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<ServerMember> Memberships { get; set; } = [];
    public ICollection<Message> Messages { get; set; } = [];
}

public sealed class Server
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public Guid OwnerId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public User Owner { get; set; } = null!;
    public ICollection<ServerMember> Members { get; set; } = [];
    public ICollection<Channel> Channels { get; set; } = [];
}

public sealed class ServerMember
{
    public Guid ServerId { get; set; }
    public Guid UserId { get; set; }
    public ServerRole Role { get; set; } = ServerRole.Member;
    public DateTime JoinedAtUtc { get; set; } = DateTime.UtcNow;

    public Server Server { get; set; } = null!;
    public User User { get; set; } = null!;
}

public sealed class Channel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ServerId { get; set; }
    public required string Name { get; set; }
    public ChannelType Type { get; set; } = ChannelType.Text;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Server Server { get; set; } = null!;
    public ICollection<Message> Messages { get; set; } = [];
}

public sealed class Message
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChannelId { get; set; }
    public Guid AuthorId { get; set; }
    public required string Content { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Channel Channel { get; set; } = null!;
    public User Author { get; set; } = null!;
}