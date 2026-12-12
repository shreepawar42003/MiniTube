using Microsoft.EntityFrameworkCore;
using MiniTube.Api.Data;
using MiniTube.Api.DTOs.Requests;
using MiniTube.Api.DTOs.Responses;
using MiniTube.Api.Interfaces;
using MiniTube.Api.Models;

namespace MiniTube.Api.Services
{
    public class VideoService : IVideoService
    {
        private readonly AppDbContext _context;

        public VideoService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IReadOnlyList<VideoResponseDto>> GetVideosAsync(
            CancellationToken cancellationToken = default)
        {
            return await _context.Videos
                .AsNoTracking()
                .OrderByDescending(v => v.CreatedAtUtc)
                .Select(v => new VideoResponseDto
                {
                    Id = v.Id,
                    Title = v.Title,
                    Description = v.Description,
                    VideoUrl = v.VideoUrl,
                    UserId = v.UserId,
                    CreatedAtUtc = v.CreatedAtUtc
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<VideoResponseDto?> GetVideoByIdAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return await _context.Videos
                .AsNoTracking()
                .Where(v => v.Id == id)
                .Select(v => new VideoResponseDto
                {
                    Id = v.Id,
                    Title = v.Title,
                    Description = v.Description,
                    VideoUrl = v.VideoUrl,
                    UserId = v.UserId,
                    CreatedAtUtc = v.CreatedAtUtc
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<VideoResponseDto?> CreateVideoAsync(
            CreateVideoRequest request,
            int userId,
            CancellationToken cancellationToken = default)
        {
            var userExists = await _context.Users
                .AnyAsync(u => u.Id == userId, cancellationToken);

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

            _context.Videos.Add(video);

            await _context.SaveChangesAsync(cancellationToken);

            return new VideoResponseDto
            {
                Id = video.Id,
                Title = video.Title,
                Description = video.Description,
                VideoUrl = video.VideoUrl,
                UserId = video.UserId,
                CreatedAtUtc = video.CreatedAtUtc
            };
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

            return true;
        }
    }
}