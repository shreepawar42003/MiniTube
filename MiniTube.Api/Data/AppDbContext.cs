using Microsoft.EntityFrameworkCore;
using MiniTube.Api.Models;

namespace MiniTube.Api.Data
{
    public partial class AppDbContext : DbContext
    {
        public AppDbContext(
            DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        public DbSet<User> Users => Set<User>();

        public DbSet<Video> Videos => Set<Video>();

        public DbSet<VideoLike> VideoLikes => Set<VideoLike>();
        public DbSet<VideoComment> VideoComments => Set<VideoComment>();

        protected override void OnModelCreating(
            ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            ConfigurePlatform(modelBuilder);

            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("Users");

                entity.HasKey(u => u.Id);

                entity.Property(u => u.Username)
                    .IsRequired()
                    .HasMaxLength(50);

                entity.Property(u => u.Email)
                    .IsRequired()
                    .HasMaxLength(254);

                entity.HasIndex(u => u.Email)
                    .IsUnique();

                entity.Property(u => u.PasswordHash)
                    .IsRequired()
                    .HasMaxLength(500);

                entity.Property(u => u.CreatedAtUtc)
                    .IsRequired();
            });

            modelBuilder.Entity<VideoLike>(entity =>
            {
                entity.HasKey(like => new { like.VideoId, like.UserId });
                entity.HasOne(like => like.Video).WithMany(video => video.Likes).HasForeignKey(like => like.VideoId);
                entity.HasOne(like => like.User).WithMany().HasForeignKey(like => like.UserId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<VideoComment>(entity =>
            {
                entity.Property(comment => comment.Text).HasMaxLength(1000);
                entity.HasIndex(comment => new { comment.VideoId, comment.Id });
                entity.HasOne(comment => comment.Video).WithMany(video => video.Comments).HasForeignKey(comment => comment.VideoId);
                entity.HasOne(comment => comment.User).WithMany().HasForeignKey(comment => comment.UserId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Video>(entity =>
            {
                entity.ToTable("Videos");
                entity.Property(v => v.VideoFileName).HasMaxLength(40);
                entity.Property(v => v.ThumbnailFileName).HasMaxLength(40).IsConcurrencyToken();

                entity.HasKey(v => v.Id);

                entity.Property(v => v.Title)
                    .IsRequired()
                    .HasMaxLength(150);

                entity.Property(v => v.Description)
                    .IsRequired()
                    .HasMaxLength(2000);

                entity.Property(v => v.VideoUrl)
                    .IsRequired()
                    .HasMaxLength(2048);

                entity.Property(v => v.CreatedAtUtc)
                    .IsRequired();

                entity.HasOne(v => v.User)
                    .WithMany(u => u.Videos)
                    .HasForeignKey(v => v.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}
