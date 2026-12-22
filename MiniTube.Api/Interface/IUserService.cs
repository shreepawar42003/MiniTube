
using MiniTube.Api.DTOs.Request;
using MiniTube.Api.DTOs.Response;

namespace MiniTube.Api.Interfaces
{
    public interface IUserService
    {
        Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

        Task<UserResponseDto?> CreateUserAsync(
            CreateUserRequest request,
            CancellationToken cancellationToken = default);

        Task<UserResponseDto?> GetUserByIdAsync(
            int id,
            CancellationToken cancellationToken = default);
    }
}
