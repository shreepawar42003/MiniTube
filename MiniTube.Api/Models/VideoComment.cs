namespace MiniTube.Api.Models;

public sealed class VideoComment
{
    public int Id { get; set; }
    public int? ParentId { get; set; }
    public int VideoId { get; set; }
    public Video Video { get; set; } = null!;
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public string Text { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
