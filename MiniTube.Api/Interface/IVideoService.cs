
using MiniTube.Api.DTOs.Requests;

using MiniTube.Api.DTOs.Responses;

namespace MiniTube.Api.Interfaces
{
    public interface IVideoService
    {
        Task<IReadOnlyList<VideoResponseDto>> GetVideosAsync(
            CancellationToken cancellationToken = default);

        Task<VideoResponseDto?> GetVideoByIdAsync(
            int id,
            CancellationToken cancellationToken = default);

        Task<VideoResponseDto?> CreateVideoAsync(
            CreateVideoRequest request,
            int userId,
            CancellationToken cancellationToken = default);

        Task<bool> UpdateVideoAsync(
            int id,
            UpdateVideoRequest request,
            int userId,
            CancellationToken cancellationToken = default);

        Task<bool> DeleteVideoAsync(
            int id,
            int userId,
            CancellationToken cancellationToken = default);
    }
}