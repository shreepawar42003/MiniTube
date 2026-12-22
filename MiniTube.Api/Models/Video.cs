namespace MiniTube.Api.Models
{
    public class Video
    {
        public int Id { get; set; }

        public string Title { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public string VideoUrl { get; set; } = string.Empty;

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public string? VideoFileName { get; set; }
        public string? ThumbnailFileName { get; set; }
        public bool IsPrivate { get; set; }
        public string Category { get; set; } = "Other";
        public int? DurationSeconds { get; set; }
        public ICollection<VideoComment> Comments { get; set; } = [];
        public long ViewCount { get; set; }
        public ICollection<VideoLike> Likes { get; set; } = new List<VideoLike>();

        public int UserId { get; set; }

        public User User { get; set; } = null!;
    }
}
