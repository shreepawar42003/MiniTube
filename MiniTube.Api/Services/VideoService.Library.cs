using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MiniTube.Api.DTOs.Response;
using MiniTube.Api.Models;

namespace MiniTube.Api.Services;

public partial class VideoService
{
    public async Task<IReadOnlyList<VideoResponseDto>> LibraryAsync(string mode, int viewer, CancellationToken ct)
    {
        var visible = Visible(viewer);
        var videos = mode switch
        {
            "liked" => visible.Where(v => v.Likes.Any(l => l.UserId == viewer)).OrderByDescending(v => v.Id),
            "history" => _context.WatchHistory.Where(h => h.UserId == viewer && (!h.Video.IsPrivate || h.Video.UserId == viewer))
                .OrderByDescending(h => h.WatchedAtUtc).Select(h => h.Video),
            _ => visible.Where(v => v.User.Channel != null && v.User.Channel.Subscribers.Any(s => s.SubscriberId == viewer))
                .OrderByDescending(v => v.Id)
        };
        return await Project(videos.Take(100), viewer).ToListAsync(ct);
    }

    public async Task<bool> CountViewAsync(int id, int? viewer, CancellationToken ct)
    {
        var video = Visible(viewer).Where(v => v.Id == id);
        if (viewer is not int user)
            return await video.ExecuteUpdateAsync(update => update.SetProperty(v => v.ViewCount, v => v.ViewCount + 1), ct) > 0;
        if (!await video.AnyAsync(ct)) return false;
        var now = DateTime.UtcNow;
        var history = _context.WatchHistory.Where(h => h.UserId == user && h.VideoId == id);
        await using var transaction = await _context.Database.BeginTransactionAsync(ct);
        var count = await history.Where(h => h.WatchedAtUtc <= now.AddMinutes(-30))
            .ExecuteUpdateAsync(update => update.SetProperty(h => h.WatchedAtUtc, now), ct);
        if (count == 0 && await history.ExecuteUpdateAsync(update => update.SetProperty(h => h.WatchedAtUtc, now), ct) == 0)
        {
            _context.WatchHistory.Add(new WatchHistory { UserId = user, VideoId = id, WatchedAtUtc = now });
            try { await _context.SaveChangesAsync(ct); }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 }) { return true; }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 }) { return false; }
            count = 1;
        }
        if (count > 0)
            await video.ExecuteUpdateAsync(update => update.SetProperty(v => v.ViewCount, v => v.ViewCount + 1), ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public async Task<StudioSummary> SummaryAsync(int user, PlatformService platform, CancellationToken ct)
    {
        var own = _context.Videos.Where(v => v.UserId == user);
        var totals = await own.GroupBy(v => v.UserId).Select(g => new
        {
            Videos = g.Count(), Views = g.Sum(v => v.ViewCount),
            Likes = g.Sum(v => v.Likes.Count), Comments = g.Sum(v => v.Comments.Count)
        }).SingleOrDefaultAsync(ct);
        var channel = await platform.OwnAsync(user, ct);
        var recent = await Project(own.OrderByDescending(v => v.Id).Take(5), user).ToListAsync(ct);
        var top = await Project(own.OrderByDescending(v => v.ViewCount).ThenByDescending(v => v.Id).Take(5), user).ToListAsync(ct);
        return new StudioSummary(channel?.SubscriberCount ?? 0, totals?.Videos ?? 0, totals?.Views ?? 0,
            totals?.Likes ?? 0, totals?.Comments ?? 0, recent, top,
            await platform.StudioCommentsAsync(user, 5, ct), await platform.ActivityAsync(user, 12, ct));
    }
}
