
using MiniTube.Api.DTOs.Request;

using MiniTube.Api.DTOs.Response;

namespace MiniTube.Api.Interfaces
{
    public partial interface IVideoService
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
