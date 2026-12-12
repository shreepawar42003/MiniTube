using System.ComponentModel.DataAnnotations;

namespace MiniTube.Api.DTOs.Requests
{
    public class CreateVideoRequest
    {
        [Required]
        [StringLength(150, MinimumLength = 3)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [StringLength(2000)]
        public string Description { get; set; } = string.Empty;

        [Required]
        [Url]
        [StringLength(2048)]
        public string VideoUrl { get; set; } = string.Empty;
    }
}