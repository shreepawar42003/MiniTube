using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MiniTube.Api.Data;
using MiniTube.Api.DTOs.Request;
using MiniTube.Api.DTOs.Response;
using MiniTube.Api.Models;

namespace MiniTube.Api.Services;

public sealed class PlatformService(AppDbContext db, MediaStorage storage)
{
    public static string Normalize(string handle) => handle.Trim().TrimStart('@').ToLowerInvariant();

    private IQueryable<ChannelResponse> Channels(IQueryable<Channel> query, int? viewer) =>
        query.AsNoTracking().Select(c => new ChannelResponse(c.Id, c.OwnerId, c.Name, c.Handle, c.Description,
            c.Avatar == null ? null : "/api/channels/" + c.Id + "/avatar/" + c.Avatar,
            c.Banner == null ? null : "/api/channels/" + c.Id + "/banner/" + c.Banner, c.CreatedAtUtc,
            c.Subscribers.Count, c.Owner.Videos.Count(v => !v.IsPrivate),
            c.Subscribers.Any(s => s.SubscriberId == viewer),
            c.Subscribers.Any(s => s.SubscriberId == viewer && s.Notify)));

    public Task<ChannelResponse?> ByHandleAsync(string handle, int? user, CancellationToken ct) =>
        Channels(db.Channels.Where(c => c.Handle == Normalize(handle)), user).SingleOrDefaultAsync(ct);

    public Task<ChannelResponse?> OwnAsync(int user, CancellationToken ct) =>
        Channels(db.Channels.Where(c => c.OwnerId == user), user).SingleOrDefaultAsync(ct);

    public Task<bool> AvailableAsync(string handle, int user, CancellationToken ct) =>
        db.Channels.AllAsync(c => c.Handle != Normalize(handle) || c.OwnerId == user, ct);

    public async Task<IReadOnlyList<ChannelResponse>> SearchAsync(string term, int? user, CancellationToken ct)
    {
        var name = term.Trim();
        if (name.Length == 0) return [];
        var handle = Normalize(term);
        var query = db.Channels.Where(c => c.Name.Contains(name) || (handle != "" && c.Handle.Contains(handle)));
        return await Channels(query.OrderBy(c => c.Name).ThenBy(c => c.Id).Take(30), user).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ChannelResponse>> SubscriptionsAsync(int user, CancellationToken ct) =>
        await Channels(db.Channels.Where(c => c.Subscribers.Any(s => s.SubscriberId == user)).OrderBy(c => c.Name),
            user).ToListAsync(ct);

    public async Task<ChannelResponse> SaveAsync(ChannelRequest request, int user, bool create, CancellationToken ct)
    {
        var channel = await db.Channels.SingleOrDefaultAsync(c => c.OwnerId == user, ct);
        if (create && channel is not null)
            throw new PlatformInputException("Handle", "This account already has a channel.");
        if (!create && channel is null)
            throw new PlatformInputException("Handle", "Create a channel first.");
        if (!await AvailableAsync(request.Handle, user, ct))
            throw new PlatformInputException("Handle", "This handle is already taken.");
        if (request.Name.Trim().Length < 3)
            throw new PlatformInputException("Name", "Enter at least 3 characters.");

        channel ??= new Channel { OwnerId = user };
        var previousAvatar = channel.Avatar;
        var previousBanner = channel.Banner;
        string? avatar = null, banner = null;
        try
        {
            avatar = await SaveImageAsync(request.Avatar, "Avatar", ct);
            banner = await SaveImageAsync(request.Banner, "Banner", ct);
            channel.Name = request.Name.Trim();
            channel.Handle = Normalize(request.Handle);
            channel.Description = request.Description?.Trim() ?? "";
            channel.Avatar = avatar ?? channel.Avatar;
            channel.Banner = banner ?? channel.Banner;
            if (create) db.Channels.Add(channel);
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            storage.Delete(avatar);
            storage.Delete(banner);
            throw new PlatformInputException("Handle", "This handle is unavailable or this account already has a channel.");
        }
        catch
        {
            storage.Delete(avatar);
            storage.Delete(banner);
            throw;
        }
        if (avatar is not null) storage.Delete(previousAvatar);
        if (banner is not null) storage.Delete(previousBanner);
        return (await OwnAsync(user, ct))!;
    }

    private async Task<string?> SaveImageAsync(IFormFile? file, string field, CancellationToken ct)
    {
        if (file is null) return null;
        try { return await storage.SaveAsync(file, false, ct); }
        catch (InvalidDataException ex) { throw new PlatformInputException(field, ex.Message); }
    }

    public async Task<(string Path, string ContentType)?> ImageAsync(int id, bool banner, string name, CancellationToken ct)
    {
        var stored = await db.Channels.Where(c => c.Id == id)
            .Select(c => banner ? c.Banner : c.Avatar).SingleOrDefaultAsync(ct);
        return stored == name ? storage.Resolve(stored) : null;
    }

    public async Task<bool> SubscribeAsync(int channelId, int user, CancellationToken ct)
    {
        var channel = await db.Channels.FindAsync([channelId], ct);
        if (channel is null || channel.OwnerId == user) return false;
        if (await db.Subscriptions.AnyAsync(s => s.ChannelId == channelId && s.SubscriberId == user, ct)) return true;

        db.Subscriptions.Add(new Subscription { ChannelId = channelId, SubscriberId = user });
        await NotifyAsync(db, channel.OwnerId, user, NotificationKind.Subscriber,
            $"subscriber:{channelId}:{user}", ct, channel: channelId);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 }) { }
        return true;
    }

    public Task<int> UnsubscribeAsync(int channel, int user, CancellationToken ct) =>
        db.Subscriptions.Where(s => s.ChannelId == channel && s.SubscriberId == user).ExecuteDeleteAsync(ct);

    public Task<int> PreferenceAsync(int channel, int user, bool notify, CancellationToken ct) =>
        db.Subscriptions.Where(s => s.ChannelId == channel && s.SubscriberId == user)
            .ExecuteUpdateAsync(update => update.SetProperty(s => s.Notify, notify), ct);

    public static async Task NotifyAsync(AppDbContext db, int recipient, int actor, NotificationKind kind,
        string key, CancellationToken ct, int? channel = null, int? video = null, int? comment = null)
    {
        if (actor == recipient || await db.Notifications.AnyAsync(n => n.RecipientId == recipient && n.EventKey == key, ct))
            return;
        db.Notifications.Add(new Notification
        {
            RecipientId = recipient, ActorId = actor, Kind = kind, EventKey = key,
            ChannelId = channel, VideoId = video, CommentId = comment
        });
    }

    public static async Task NotifyPublicationAsync(AppDbContext db, int owner, int video, CancellationToken ct)
    {
        var recipients = await db.Subscriptions.Where(s => s.Channel.OwnerId == owner && s.Notify)
            .Select(s => new { s.ChannelId, s.SubscriberId }).ToListAsync(ct);
        foreach (var recipient in recipients)
        {
            await NotifyAsync(db, recipient.SubscriberId, owner, NotificationKind.Publication,
                $"published:{video}", ct, channel: recipient.ChannelId, video: video);
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<object> InboxAsync(int user, CancellationToken ct)
    {
        var unread = await Inbox(user).CountAsync(n => !n.Read, ct);
        var rows = await ActivityAsync(user, 40, ct);
        return new { unread, items = rows };
    }

    private IQueryable<Notification> Inbox(int user) => db.Notifications.AsNoTracking()
        .Where(n => n.RecipientId == user && (n.Video == null || !n.Video.IsPrivate || n.Video.UserId == user));

    public async Task<IReadOnlyList<NotificationResponse>> ActivityAsync(int user, int take, CancellationToken ct) =>
        await Inbox(user).OrderByDescending(n => n.Id).Take(take).Select(n => new NotificationResponse(n.Id,
            n.Kind.ToString(), n.Actor.Channel == null ? n.Actor.Username : n.Actor.Channel.Name,
            n.Actor.Channel == null || n.Actor.Channel.Avatar == null ? null :
                "/api/channels/" + n.Actor.Channel.Id + "/avatar/" + n.Actor.Channel.Avatar,
            n.Actor.Channel == null ? null : n.Actor.Channel.Handle, n.VideoId, n.Video == null ? null : n.Video.Title,
            n.CommentId, n.CreatedAtUtc, n.Read)).ToListAsync(ct);

    public Task<int> MarkReadAsync(int user, int? id, CancellationToken ct) =>
        Inbox(user).Where(n => id == null || n.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(n => n.Read, true), ct);

    public Task<int> RemoveHistoryAsync(int user, int? id, CancellationToken ct) =>
        db.WatchHistory.Where(h => h.UserId == user && (id == null || h.VideoId == id)).ExecuteDeleteAsync(ct);

    public async Task<IReadOnlyList<StudioComment>> StudioCommentsAsync(int user, int take, CancellationToken ct) =>
        await db.VideoComments.AsNoTracking().Where(c => c.Video.UserId == user && c.ParentId == null)
            .OrderByDescending(c => c.Id).Take(take).Select(c => new StudioComment(c.Id, c.VideoId, c.Video.Title,
                c.UserId, c.User.Channel == null ? c.User.Username : c.User.Channel.Name, c.Text, c.CreatedAtUtc))
            .ToListAsync(ct);

    public async Task<object?> AccountAsync(int user, CancellationToken ct) =>
        await db.Users.Where(u => u.Id == user)
            .Select(u => new { u.Username, u.Email, u.CreatedAtUtc }).SingleOrDefaultAsync(ct);
}

public sealed class PlatformInputException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}
