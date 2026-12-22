using System.ComponentModel.DataAnnotations;

namespace MiniTube.Api.DTOs.Request;

public sealed class ChannelRequest
{
    [Required, StringLength(80, MinimumLength = 3)]
    public string Name { get; set; } = "";
    [Required, RegularExpression(@"@?[a-zA-Z0-9_]{3,30}", ErrorMessage = "Use 3–30 letters, numbers or underscores.")]
    public string Handle { get; set; } = "";
    [StringLength(1000)]
    public string? Description { get; set; }
    public IFormFile? Avatar { get; set; }
    public IFormFile? Banner { get; set; }
}

public sealed record NotificationPreference(bool Notify);
