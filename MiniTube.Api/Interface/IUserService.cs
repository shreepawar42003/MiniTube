
using MiniTube.Api.DTOs.Requests;
using MiniTube.Api.DTOs.Responses;

namespace MiniTube.Api.Interfaces
{
    public interface IUserService
    {
        Task<UserResponseDto?> CreateUserAsync(
            CreateUserRequest request,
            CancellationToken cancellationToken = default);

        Task<UserResponseDto?> GetUserByIdAsync(
            int id,
            CancellationToken cancellationToken = default);
    }
}