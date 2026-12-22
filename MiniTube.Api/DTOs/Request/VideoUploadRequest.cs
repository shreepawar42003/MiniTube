using System.ComponentModel.DataAnnotations;

namespace MiniTube.Api.DTOs.Request;

public class VideoMetadataRequest
{
    [Required, StringLength(150, MinimumLength = 3)]
    public string Title { get; set; } = "";

    [StringLength(2000)]
    public string? Description { get; set; }

    public bool? IsPrivate { get; set; }
    [RegularExpression("Other|Gaming|Music|Education|Technology|Entertainment|Sports|Travel")]
    public string? Category { get; set; }
    [Range(1, 86400)]
    public int? DurationSeconds { get; set; }

    public IFormFile? Thumbnail { get; set; }
}

public sealed class VideoUploadRequest : VideoMetadataRequest
{
    [Required]
    public IFormFile Video { get; set; } = null!;
}

public sealed record CommentRequest([Required, StringLength(1000)] string Text, int? ParentId);

