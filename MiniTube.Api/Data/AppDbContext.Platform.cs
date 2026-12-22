using Microsoft.EntityFrameworkCore;
using MiniTube.Api.Models;

namespace MiniTube.Api.Data;

public partial class AppDbContext
{
    public DbSet<Channel> Channels => Set<Channel>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<WatchHistory> WatchHistory => Set<WatchHistory>();

    private static void ConfigurePlatform(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Channel>(channel =>
        {
            channel.HasIndex(c => c.Handle).IsUnique();
            channel.HasIndex(c => c.OwnerId).IsUnique();
            channel.Property(c => c.Handle).HasMaxLength(30);
            channel.Property(c => c.Name).HasMaxLength(80);
            channel.Property(c => c.Description).HasMaxLength(1000);
            channel.Property(c => c.Avatar).HasMaxLength(40).IsConcurrencyToken();
            channel.Property(c => c.Banner).HasMaxLength(40).IsConcurrencyToken();
            channel.HasOne(c => c.Owner).WithOne(u => u.Channel).HasForeignKey<Channel>(c => c.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Subscription>(subscription =>
        {
            subscription.HasKey(s => new { s.ChannelId, s.SubscriberId });
            subscription.HasOne(s => s.Channel).WithMany(c => c.Subscribers).HasForeignKey(s => s.ChannelId);
            subscription.HasOne(s => s.Subscriber).WithMany().HasForeignKey(s => s.SubscriberId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<WatchHistory>(history =>
        {
            history.HasKey(h => new { h.UserId, h.VideoId });
            history.HasOne(h => h.Video).WithMany().HasForeignKey(h => h.VideoId);
            history.HasOne(h => h.User).WithMany().HasForeignKey(h => h.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Notification>(notification =>
        {
            notification.HasIndex(n => new { n.RecipientId, n.Read, n.Id });
            notification.HasIndex(n => new { n.RecipientId, n.EventKey }).IsUnique();
            notification.Property(n => n.EventKey).HasMaxLength(90);
            notification.HasOne(n => n.Recipient).WithMany().HasForeignKey(n => n.RecipientId).OnDelete(DeleteBehavior.Restrict);
            notification.HasOne(n => n.Actor).WithMany().HasForeignKey(n => n.ActorId).OnDelete(DeleteBehavior.Restrict);
            notification.HasOne(n => n.Video).WithMany().HasForeignKey(n => n.VideoId).OnDelete(DeleteBehavior.Cascade);
            notification.HasOne(n => n.Channel).WithMany().HasForeignKey(n => n.ChannelId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Video>().Property(v => v.Category).HasMaxLength(24).HasDefaultValue("Other");
        modelBuilder.Entity<VideoComment>().HasOne<VideoComment>().WithMany().HasForeignKey(c => c.ParentId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
