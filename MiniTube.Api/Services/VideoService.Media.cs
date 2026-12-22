using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MiniTube.Api.DTOs.Request;
using MiniTube.Api.DTOs.Response;
using MiniTube.Api.Models;

namespace MiniTube.Api.Services;

public partial class VideoService
{
    private IQueryable<Video> Visible(int? viewer) =>
        _context.Videos.Where(v => !v.IsPrivate || v.UserId == viewer);

    private IQueryable<VideoResponseDto> Project(IQueryable<Video> query, int? viewer = null) =>
        query.AsNoTracking().Select(v => new VideoResponseDto
        {
            Id = v.Id, Title = v.Title, Description = v.Description,
            VideoUrl = v.VideoFileName == null ? v.VideoUrl : "/api/videos/" + v.Id + "/playback",
            UserId = v.UserId, Username = v.User.Channel == null ? v.User.Username : v.User.Channel.Name,
            CreatedAtUtc = v.CreatedAtUtc,
            ChannelHandle = v.User.Channel == null ? null : v.User.Channel.Handle,
            AvatarUrl = v.User.Channel == null || v.User.Channel.Avatar == null ? null :
                "/api/channels/" + v.User.Channel.Id + "/avatar/" + v.User.Channel.Avatar,
            SubscriberCount = v.User.Channel == null ? 0 : v.User.Channel.Subscribers.Count,
            ThumbnailUrl = v.ThumbnailFileName == null ? null : "/api/videos/" + v.Id + "/thumbnail?version=" + v.ThumbnailFileName,
            ViewCount = v.ViewCount, LikeCount = v.Likes.Count, CommentCount = v.Comments.Count,
            IsPrivate = v.IsPrivate, Category = v.Category, DurationSeconds = v.DurationSeconds,
            Liked = viewer.HasValue && v.Likes.Any(like => like.UserId == viewer)
        });

    public async Task<IReadOnlyList<VideoResponseDto>> BrowseAsync(string? search, int? creator, CancellationToken ct,
        string? category = null, string? sort = null, int? mine = null)
    {
        var query = _context.Videos.Where(v => !v.IsPrivate);
        if (mine.HasValue)
            query = _context.Videos.Where(v => v.UserId == mine);
        if (creator.HasValue)
            query = query.Where(video => video.UserId == creator);
        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(v => v.Category == category);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var handle = PlatformService.Normalize(term);
            query = query.Where(v => v.Title.Contains(term) || v.Description.Contains(term) ||
                v.User.Username.Contains(term) || (v.User.Channel != null &&
                    (v.User.Channel.Name.Contains(term) || (handle != "" && v.User.Channel.Handle.Contains(handle)))));
        }
        var ordered = sort switch
        {
            "oldest" => query.OrderBy(v => v.CreatedAtUtc).ThenBy(v => v.Id),
            "popular" => query.OrderByDescending(v => v.ViewCount).ThenByDescending(v => v.Id),
            _ => query.OrderByDescending(v => v.CreatedAtUtc).ThenByDescending(v => v.Id)
        };
        return await Project(ordered.Take(100), mine).ToListAsync(ct);
    }

    public Task<VideoResponseDto?> WatchAsync(int id, int? viewer, CancellationToken ct) =>
        Project(Visible(viewer).Where(v => v.Id == id), viewer).SingleOrDefaultAsync(ct);

    public async Task<VideoResponseDto> UploadAsync(VideoUploadRequest request, int userId, CancellationToken ct)
    {
        if (!await _context.Channels.AnyAsync(c => c.OwnerId == userId, ct))
            throw new PlatformInputException("Channel", "Create a channel before publishing a video.");
        if (request.Thumbnail is null)
            throw new PlatformInputException("Thumbnail", "Select a thumbnail.");

        string? videoFile = null, thumbnailFile = null;
        var video = new Video
        {
            Title = request.Title.Trim(), Description = request.Description?.Trim() ?? "", UserId = userId,
            IsPrivate = request.IsPrivate ?? false, Category = request.Category ?? "Other",
            DurationSeconds = request.DurationSeconds
        };
        try
        {
            videoFile = await SaveMediaAsync(request.Video, true, "Video", ct);
            thumbnailFile = await SaveMediaAsync(request.Thumbnail, false, "Thumbnail", ct);
            video.VideoFileName = videoFile;
            video.ThumbnailFileName = thumbnailFile;
            await using var transaction = await _context.Database.BeginTransactionAsync(ct);
            _context.Videos.Add(video);
            await _context.SaveChangesAsync(ct);
            if (!video.IsPrivate)
                await PlatformService.NotifyPublicationAsync(_context, userId, video.Id, ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            _storage.Delete(videoFile);
            _storage.Delete(thumbnailFile);
            throw;
        }
        return (await WatchAsync(video.Id, userId, ct))!;
    }

    private async Task<string> SaveMediaAsync(IFormFile file, bool video, string field, CancellationToken ct)
    {
        try { return await _storage.SaveAsync(file, video, ct); }
        catch (InvalidDataException ex) { throw new PlatformInputException(field, ex.Message); }
    }

    public async Task<bool> EditAsync(int id, VideoMetadataRequest request, int userId, CancellationToken ct)
    {
        var video = await _context.Videos.SingleOrDefaultAsync(v => v.Id == id && v.UserId == userId, ct);
        if (video is null)
            return false;
        var previous = video.ThumbnailFileName;
        var wasPrivate = video.IsPrivate;
        string? replacement = null;
        try
        {
            if (request.Thumbnail is not null)
            {
                replacement = await SaveMediaAsync(request.Thumbnail, false, "Thumbnail", ct);
                video.ThumbnailFileName = replacement;
            }
            video.Title = request.Title.Trim();
            video.Description = request.Description?.Trim() ?? "";
            video.IsPrivate = request.IsPrivate ?? video.IsPrivate;
            video.Category = request.Category ?? video.Category;
            await using var transaction = await _context.Database.BeginTransactionAsync(ct);
            await _context.SaveChangesAsync(ct);
            if (wasPrivate && !video.IsPrivate)
                await PlatformService.NotifyPublicationAsync(_context, userId, video.Id, ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            _storage.Delete(replacement);
            throw;
        }
        if (replacement is not null)
            _storage.Delete(previous);
        return true;
    }

    public async Task<(string Path, string ContentType)?> MediaAsync(int id, bool thumbnail, CancellationToken ct, int? viewer = null)
    {
        var name = await Visible(viewer).Where(v => v.Id == id)
            .Select(v => thumbnail ? v.ThumbnailFileName : v.VideoFileName).SingleOrDefaultAsync(ct);
        var media = _storage.Resolve(name);
        return media.HasValue && File.Exists(media.Value.Path) ? media : null;
    }

    public async Task<bool> SetLikeAsync(int id, int userId, bool liked, CancellationToken ct)
    {
        var video = await Visible(userId).Where(v => v.Id == id).Select(v => new { v.UserId }).SingleOrDefaultAsync(ct);
        if (video is null) return false;
        var query = _context.VideoLikes.Where(l => l.VideoId == id && l.UserId == userId);
        if (!liked)
        {
            await query.ExecuteDeleteAsync(ct);
            return true;
        }
        if (await query.AnyAsync(ct)) return true;
        _context.VideoLikes.Add(new VideoLike { VideoId = id, UserId = userId });
        await PlatformService.NotifyAsync(_context, video.UserId, userId, NotificationKind.Like, $"like:{id}:{userId}", ct, video: id);
        try { await _context.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 }) { }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 }) { return false; }
        return true;
    }

    public async Task<IReadOnlyList<CommentResponse>> CommentsAsync(int id, CancellationToken ct, int? viewer = null) =>
        await _context.VideoComments.AsNoTracking().Where(c => c.VideoId == id && (!c.Video.IsPrivate || c.Video.UserId == viewer))
            .OrderByDescending(c => c.Id).Select(c => new CommentResponse(c.Id, c.UserId,
                c.User.Channel == null ? c.User.Username : c.User.Channel.Name, c.Text, c.CreatedAtUtc, c.ParentId,
                c.User.Channel == null || c.User.Channel.Avatar == null ? null :
                    "/api/channels/" + c.User.Channel.Id + "/avatar/" + c.User.Channel.Avatar)).ToListAsync(ct);

    public async Task<CommentResponse?> CommentAsync(int id, int userId, string text, CancellationToken ct, int? parentId = null)
    {
        var user = await _context.Users.Include(u => u.Channel).SingleOrDefaultAsync(u => u.Id == userId, ct);
        var video = await Visible(userId).Where(v => v.Id == id).Select(v => new { v.UserId }).SingleOrDefaultAsync(ct);
        if (user is null || video is null) return null;
        var recipient = video.UserId;
        if (parentId.HasValue)
        {
            var parent = await _context.VideoComments.Where(c => c.Id == parentId && c.VideoId == id && c.ParentId == null)
                .Select(c => new { c.UserId }).SingleOrDefaultAsync(ct);
            if (parent is null) return null;
            recipient = parent.UserId;
        }
        var comment = new VideoComment { VideoId = id, UserId = userId, Text = text.Trim(), ParentId = parentId };
        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(ct);
            _context.VideoComments.Add(comment);
            await _context.SaveChangesAsync(ct);
            var kind = parentId.HasValue ? NotificationKind.Reply : NotificationKind.Comment;
            await PlatformService.NotifyAsync(_context, recipient, userId, kind, $"comment:{comment.Id}", ct,
                video: id, comment: comment.Id);
            await _context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 }) { return null; }
        var channel = user.Channel;
        return new CommentResponse(comment.Id, userId, channel?.Name ?? user.Username, comment.Text, comment.CreatedAtUtc,
            parentId, channel?.Avatar is null ? null : $"/api/channels/{channel.Id}/avatar/{channel.Avatar}");
    }

    public async Task<bool> EditCommentAsync(int id, int commentId, int userId, string text, CancellationToken ct) =>
        await _context.VideoComments.Where(c => c.VideoId == id && c.Id == commentId && c.UserId == userId &&
            (!c.Video.IsPrivate || c.Video.UserId == userId))
            .ExecuteUpdateAsync(update => update.SetProperty(c => c.Text, text.Trim()), ct) > 0;

    public async Task<bool> DeleteCommentAsync(int id, int commentId, int userId, CancellationToken ct)
    {
        var own = _context.VideoComments.Where(c => c.VideoId == id && c.Id == commentId && c.UserId == userId);
        await using var transaction = await _context.Database.BeginTransactionAsync(ct);
        if (!await own.AnyAsync(ct)) return false;
        // Keep replies by other users as top-level comments after their parent is removed.
        await _context.VideoComments.Where(c => c.ParentId == commentId)
            .ExecuteUpdateAsync(update => update.SetProperty(c => c.ParentId, (int?)null), ct);
        var deleted = await own.ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        return deleted > 0;
    }
}
