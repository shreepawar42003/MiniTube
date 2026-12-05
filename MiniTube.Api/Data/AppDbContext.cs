using Microsoft.EntityFrameworkCore;
using MiniTube.Api.Models;

namespace MiniTube.Api.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(
            DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        public DbSet<User> Users => Set<User>();

        public DbSet<Video> Videos => Set<Video>();

        protected override void OnModelCreating(
            ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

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

            modelBuilder.Entity<Video>(entity =>
            {
                entity.ToTable("Videos");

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