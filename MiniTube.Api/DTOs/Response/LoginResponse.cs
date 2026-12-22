namespace MiniTube.Api.DTOs.Response;

public sealed record LoginResponse(string Token, DateTime ExpiresAtUtc, UserResponseDto User);
