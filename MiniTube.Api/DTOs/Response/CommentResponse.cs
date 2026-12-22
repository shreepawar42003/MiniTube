namespace MiniTube.Api.DTOs.Response;

public sealed record CommentResponse(int Id, int UserId, string Username, string Text, DateTime CreatedAtUtc, int? ParentId = null, string? AvatarUrl = null);
