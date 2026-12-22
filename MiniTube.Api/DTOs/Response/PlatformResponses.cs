namespace MiniTube.Api.DTOs.Response;

public sealed record ChannelResponse(int Id, int OwnerId, string Name, string Handle, string Description,
    string? AvatarUrl, string? BannerUrl, DateTime CreatedAtUtc, int SubscriberCount, int VideoCount,
    bool Subscribed, bool Notify);

public sealed record NotificationResponse(int Id, string Kind, string ActorName, string? AvatarUrl,
    string? Handle, int? VideoId, string? VideoTitle, int? CommentId, DateTime CreatedAtUtc, bool Read);

public sealed record StudioComment(int Id, int VideoId, string VideoTitle, int UserId, string Username,
    string Text, DateTime CreatedAtUtc);

public sealed record StudioSummary(int Subscribers, int Videos, long Views, int Likes, int Comments,
    IReadOnlyList<VideoResponseDto> Recent, IReadOnlyList<VideoResponseDto> Top,
    IReadOnlyList<StudioComment> RecentComments, IReadOnlyList<NotificationResponse> Activity);
