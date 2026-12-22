namespace MiniTube.Api.DTOs.Response
{
    public class VideoResponseDto
    {
        public int Id { get; set; }

        public string Title { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public string VideoUrl { get; set; } = string.Empty;

        public string? ThumbnailUrl { get; set; }
        public string Username { get; set; } = "";
        public long ViewCount { get; set; }
        public int LikeCount { get; set; }
        public bool Liked { get; set; }

        public string? ChannelHandle { get; set; }
        public string? AvatarUrl { get; set; }
        public int SubscriberCount { get; set; }
        public int CommentCount { get; set; }
        public bool IsPrivate { get; set; }
        public string Category { get; set; } = "Other";
        public int? DurationSeconds { get; set; }

        public int UserId { get; set; }

        public DateTime CreatedAtUtc { get; set; }
    }
}
