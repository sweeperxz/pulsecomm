using Microsoft.EntityFrameworkCore;
using PulseComm.Api.Domain;

namespace PulseComm.Api.Data;

public sealed class PulseCommDbContext(DbContextOptions<PulseCommDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Server> Servers => Set<Server>();
    public DbSet<ServerMember> ServerMembers => Set<ServerMember>();
    public DbSet<Channel> Channels => Set<Channel>();
    public DbSet<Message> Messages => Set<Message>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.Email).IsUnique();
            entity.HasIndex(u => u.Username).IsUnique();
            entity.Property(u => u.Username).HasMaxLength(32);
            entity.Property(u => u.Email).HasMaxLength(128);
        });

        modelBuilder.Entity<Server>(entity =>
        {
            entity.Property(s => s.Name).HasMaxLength(64);
            entity.HasOne(s => s.Owner)
                  .WithMany()
                  .HasForeignKey(s => s.OwnerId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ServerMember>(entity =>
        {
            entity.HasKey(m => new { m.ServerId, m.UserId });
            entity.HasOne(m => m.Server)
                  .WithMany(s => s.Members)
                  .HasForeignKey(m => m.ServerId);
            entity.HasOne(m => m.User)
                  .WithMany(u => u.Memberships)
                  .HasForeignKey(m => m.UserId);
        });

        modelBuilder.Entity<Channel>(entity =>
        {
            entity.Property(c => c.Name).HasMaxLength(48);
            entity.HasIndex(c => new { c.ServerId, c.Name }).IsUnique();
            entity.HasOne(c => c.Server)
                  .WithMany(s => s.Channels)
                  .HasForeignKey(c => c.ServerId);
        });

        modelBuilder.Entity<Message>(entity =>
        {
            entity.Property(m => m.Content).HasMaxLength(2000);
            entity.HasIndex(m => new { m.ChannelId, m.CreatedAtUtc });
            entity.HasOne(m => m.Channel)
                  .WithMany(c => c.Messages)
                  .HasForeignKey(m => m.ChannelId);
            entity.HasOne(m => m.Author)
                  .WithMany(u => u.Messages)
                  .HasForeignKey(m => m.AuthorId)
                  .OnDelete(DeleteBehavior.Restrict);
        });
    }
}