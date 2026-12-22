using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniTube.Api.DTOs.Request;
using MiniTube.Api.DTOs.Response;
using MiniTube.Api.Interfaces;

namespace MiniTube.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public partial class VideosController : ControllerBase
    {
        private readonly IVideoService _videoService;

        public VideosController(IVideoService videoService)
        {
            _videoService = videoService;
        }

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<VideoResponseDto>>> GetVideos(
            [FromQuery, System.ComponentModel.DataAnnotations.StringLength(150)] string? search,
            [FromQuery] int? creator,
            [FromQuery] string? category,
            [FromQuery] string? sort,
            CancellationToken cancellationToken)
        {
            var videos = await _videoService
                .BrowseAsync(search, creator, cancellationToken, category, sort);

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
                .WatchAsync(id, ViewerId, cancellationToken);

            if (video is null)
                return NotFound();

            return Ok(video);
        }

        [Authorize]
        [HttpPost]
        public async Task<ActionResult<VideoResponseDto>> CreateVideo(
            [FromBody] CreateVideoRequest request,
            CancellationToken cancellationToken)
        {
            var userId = OwnerId;
            if (userId <= 0)
                return BadRequest("Invalid user ID.");

            var video = await _videoService.CreateVideoAsync(
                request,
                userId,
                cancellationToken);

            if (video is null)
                return BadRequest("Create a channel before publishing a video.");

            return CreatedAtAction(
                nameof(GetVideoById),
                new { id = video.Id },
                video);
        }

        [Authorize]
        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateVideo(
            int id,
            [FromBody] UpdateVideoRequest request,
            CancellationToken cancellationToken)
        {
            var userId = OwnerId;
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

        [Authorize]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteVideo(
            int id,
            CancellationToken cancellationToken)
        {
            var userId = OwnerId;
            if (id <= 0 || userId <= 0)
                return BadRequest("Invalid video or user ID.");

            bool deleted;
            try { deleted = await _videoService.DeleteVideoAsync(
                id,
                userId,
                cancellationToken); }
            catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException) { return Conflict("This video changed. Reload it and try again."); }

            if (!deleted)
                return NotFound();

            return NoContent();
        }
    }
}
