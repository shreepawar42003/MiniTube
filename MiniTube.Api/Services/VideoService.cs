using Microsoft.EntityFrameworkCore;
using MiniTube.Api.Data;
using MiniTube.Api.DTOs.Request;
using MiniTube.Api.DTOs.Response;
using MiniTube.Api.Interfaces;
using MiniTube.Api.Models;

namespace MiniTube.Api.Services
{
    public partial class VideoService : IVideoService
    {
        private readonly AppDbContext _context;

        private readonly MediaStorage _storage;

        public VideoService(AppDbContext context, MediaStorage storage)
        {
            _context = context;
            _storage = storage;
        }

        public Task<IReadOnlyList<VideoResponseDto>> GetVideosAsync(CancellationToken cancellationToken = default) =>
            BrowseAsync(null, null, cancellationToken);

        public Task<VideoResponseDto?> GetVideoByIdAsync(int id, CancellationToken cancellationToken = default) =>
            WatchAsync(id, null, cancellationToken);

        public async Task<VideoResponseDto?> CreateVideoAsync(
            CreateVideoRequest request,
            int userId,
            CancellationToken cancellationToken = default)
        {
            var userExists = await _context.Channels
                .AnyAsync(u => u.OwnerId == userId, cancellationToken);

            if (!userExists)
                return null;

            var video = new Video
            {
                Title = request.Title.Trim(),
                Description = request.Description.Trim(),
                VideoUrl = request.VideoUrl.Trim(),
                UserId = userId,
                CreatedAtUtc = DateTime.UtcNow
            };

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            _context.Videos.Add(video);

            await _context.SaveChangesAsync(cancellationToken);

            await PlatformService.NotifyPublicationAsync(_context, userId, video.Id, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return await GetVideoByIdAsync(video.Id, cancellationToken);
        }

        public async Task<bool> UpdateVideoAsync(
            int id,
            UpdateVideoRequest request,
            int userId,
            CancellationToken cancellationToken = default)
        {
            var video = await _context.Videos
                .FirstOrDefaultAsync(
                    v => v.Id == id && v.UserId == userId,
                    cancellationToken);

            if (video is null)
                return false;

            video.Title = request.Title.Trim();
            video.Description = request.Description.Trim();
            if (video.VideoFileName is null)
                video.VideoUrl = request.VideoUrl.Trim();

            await _context.SaveChangesAsync(cancellationToken);

            return true;
        }

        public async Task<bool> DeleteVideoAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default)
        {
            var video = await _context.Videos
                .FirstOrDefaultAsync(
                    v => v.Id == id && v.UserId == userId,
                    cancellationToken);

            if (video is null)
                return false;

            _context.Videos.Remove(video);

            await _context.SaveChangesAsync(cancellationToken);
            _storage.Delete(video.VideoFileName);
            _storage.Delete(video.ThumbnailFileName);

            return true;
        }
    }
}
