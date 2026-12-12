using Microsoft.AspNetCore.Mvc;
using MiniTube.Api.DTOs.Requests;
using MiniTube.Api.DTOs.Responses;
using MiniTube.Api.Interfaces;

namespace MiniTube.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class VideosController : ControllerBase
    {
        private readonly IVideoService _videoService;

        public VideosController(IVideoService videoService)
        {
            _videoService = videoService;
        }

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<VideoResponseDto>>> GetVideos(
            CancellationToken cancellationToken)
        {
            var videos = await _videoService
                .GetVideosAsync(cancellationToken);

            return Ok(videos);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<VideoResponseDto>> GetVideoById(
            int id,
            CancellationToken cancellationToken)
        {
            if (id <= 0)
                return BadRequest("Invalid video ID.");

            var video = await _videoService
                .GetVideoByIdAsync(id, cancellationToken);

            if (video is null)
                return NotFound();

            return Ok(video);
        }

        [HttpPost]
        public async Task<ActionResult<VideoResponseDto>> CreateVideo(
            [FromBody] CreateVideoRequest request,
            [FromQuery] int userId,
            CancellationToken cancellationToken)
        {
            if (userId <= 0)
                return BadRequest("Invalid user ID.");

            var video = await _videoService.CreateVideoAsync(
                request,
                userId,
                cancellationToken);

            if (video is null)
                return NotFound("User not found.");

            return CreatedAtAction(
                nameof(GetVideoById),
                new { id = video.Id },
                video);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateVideo(
            int id,
            [FromBody] UpdateVideoRequest request,
            [FromQuery] int userId,
            CancellationToken cancellationToken)
        {
            if (id <= 0 || userId <= 0)
                return BadRequest("Invalid video or user ID.");

            var updated = await _videoService.UpdateVideoAsync(
                id,
                request,
                userId,
                cancellationToken);

            if (!updated)
                return NotFound();

            return NoContent();
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteVideo(
            int id,
            [FromQuery] int userId,
            CancellationToken cancellationToken)
        {
            if (id <= 0 || userId <= 0)
                return BadRequest("Invalid video or user ID.");

            var deleted = await _videoService.DeleteVideoAsync(
                id,
                userId,
                cancellationToken);

            if (!deleted)
                return NotFound();

            return NoContent();
        }
    }
}