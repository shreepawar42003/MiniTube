namespace MiniTube.Api.Models;

public sealed class Channel
{
    public int Id { get; set; }
    public int OwnerId { get; set; }
    public User Owner { get; set; } = null!;
    public string Name { get; set; } = "";
    public string Handle { get; set; } = "";
    public string Description { get; set; } = "";
    public string? Avatar { get; set; }
    public string? Banner { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<Subscription> Subscribers { get; set; } = [];
}

public sealed class Subscription
{
    public int ChannelId { get; set; }
    public Channel Channel { get; set; } = null!;
    public int SubscriberId { get; set; }
    public User Subscriber { get; set; } = null!;
    public bool Notify { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class WatchHistory
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int VideoId { get; set; }
    public Video Video { get; set; } = null!;
    public DateTime WatchedAtUtc { get; set; }
}
