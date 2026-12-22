using System.ComponentModel.DataAnnotations;

namespace MiniTube.Api.DTOs.Request;

public sealed record LoginRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(100)] string Password);
