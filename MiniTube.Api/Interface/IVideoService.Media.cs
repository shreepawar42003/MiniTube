using MiniTube.Api.DTOs.Request;
using MiniTube.Api.DTOs.Response;
using MiniTube.Api.Services;

namespace MiniTube.Api.Interfaces;

public partial interface IVideoService
{
    Task<IReadOnlyList<VideoResponseDto>> BrowseAsync(string? search, int? creator, CancellationToken ct,
        string? category = null, string? sort = null, int? mine = null);
    Task<IReadOnlyList<VideoResponseDto>> LibraryAsync(string mode, int viewer, CancellationToken ct);
    Task<StudioSummary> SummaryAsync(int user, PlatformService platform, CancellationToken ct);
    Task<VideoResponseDto?> WatchAsync(int id, int? viewer, CancellationToken ct);
    Task<VideoResponseDto> UploadAsync(VideoUploadRequest request, int userId, CancellationToken ct);
    Task<bool> EditAsync(int id, VideoMetadataRequest request, int userId, CancellationToken ct);
    Task<(string Path, string ContentType)?> MediaAsync(int id, bool thumbnail, CancellationToken ct, int? viewer = null);
    Task<bool> CountViewAsync(int id, int? viewer, CancellationToken ct);
    Task<bool> SetLikeAsync(int id, int userId, bool liked, CancellationToken ct);
    Task<IReadOnlyList<CommentResponse>> CommentsAsync(int id, CancellationToken ct, int? viewer = null);
    Task<CommentResponse?> CommentAsync(int id, int userId, string text, CancellationToken ct, int? parentId = null);
    Task<bool> EditCommentAsync(int id, int commentId, int userId, string text, CancellationToken ct);
    Task<bool> DeleteCommentAsync(int id, int commentId, int userId, CancellationToken ct);
}
