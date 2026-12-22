namespace MiniTube.Api.Models;

public enum NotificationKind { Subscriber, Like, Comment, Reply, Publication }

public sealed class Notification
{
    public int Id { get; set; }
    public int RecipientId { get; set; }
    public User Recipient { get; set; } = null!;
    public int ActorId { get; set; }
    public User Actor { get; set; } = null!;
    public NotificationKind Kind { get; set; }
    public int? ChannelId { get; set; }
    public Channel? Channel { get; set; }
    public int? VideoId { get; set; }
    public Video? Video { get; set; }
    public int? CommentId { get; set; }
    public string EventKey { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool Read { get; set; }
}
