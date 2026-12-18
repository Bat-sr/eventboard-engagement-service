using Microsoft.EntityFrameworkCore;
using EventBoard.EngagementService.Models;

namespace EventBoard.EngagementService.Data;

public class EngagementDbContext : DbContext
{
    public EngagementDbContext(DbContextOptions<EngagementDbContext> options) : base(options) { }

    public DbSet<Notification> Notifications { get; set; }
    public DbSet<Review> Reviews { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // The foreign key to users is gone (users live in user-service). The id stays as a plain, indexed column.
        builder.Entity<Notification>().HasIndex(n => n.UserId);

        // One source key can only be stored once. PostgreSQL allows many NULLs in a unique index.
        builder.Entity<Notification>()
            .HasIndex(n => n.SourceKey)
            .IsUnique();

        builder.Entity<Review>().HasIndex(r => r.RevieweeId);
    }
}
