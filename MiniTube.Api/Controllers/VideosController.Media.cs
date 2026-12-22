using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniTube.Api.DTOs.Request;
using MiniTube.Api.DTOs.Response;
using MiniTube.Api.Services;

namespace MiniTube.Api.Controllers;

public partial class VideosController
{
    private int? ViewerId => int.TryParse(User.FindFirstValue("sub"), CultureInfo.InvariantCulture, out var id) ? id : null;
    private int OwnerId => ViewerId!.Value;

    [HttpGet("upload-limits")]
    public IActionResult UploadLimits([FromServices] IConfiguration configuration) =>
        Ok(new { videoMaxBytes = MediaStorage.VideoLimit(configuration), thumbnailMaxBytes = MediaStorage.ThumbnailLimit(configuration) });

    [Authorize, HttpGet("mine")]
    public Task<IReadOnlyList<VideoResponseDto>> Mine(CancellationToken ct) =>
        _videoService.BrowseAsync(null, null, ct, mine: OwnerId);

    [Authorize, HttpGet("library/{mode:regex(^(liked|history|subscriptions)$)}")]
    public Task<IReadOnlyList<VideoResponseDto>> Library(string mode, CancellationToken ct) =>
        _videoService.LibraryAsync(mode, OwnerId, ct);

    [Authorize, HttpGet("studio")]
    public Task<StudioSummary> Summary([FromServices] PlatformService platform, CancellationToken ct) =>
        _videoService.SummaryAsync(OwnerId, platform, ct);

    [Authorize, HttpPost("upload"), Consumes("multipart/form-data")]
    public async Task<ActionResult<VideoResponseDto>> Upload([FromForm] VideoUploadRequest request, CancellationToken ct)
    {
        if (request.Title.Trim().Length < 3) return FieldError("Title", "Enter a title of at least 3 characters.");
        try
        {
            var video = await _videoService.UploadAsync(request, OwnerId, ct);
            return CreatedAtAction(nameof(GetVideoById), new { id = video.Id }, video);
        }
        catch (PlatformInputException ex) { return FieldError(ex.Field, ex.Message); }
    }

    [Authorize, HttpPut("{id:int}/metadata"), Consumes("multipart/form-data")]
    public async Task<IActionResult> Edit(int id, [FromForm] VideoMetadataRequest request, CancellationToken ct)
    {
        if (request.Title.Trim().Length < 3) return FieldError("Title", "Enter a title of at least 3 characters.");
        try { return await _videoService.EditAsync(id, request, OwnerId, ct) ? NoContent() : NotFound(); }
        catch (PlatformInputException ex) { return FieldError(ex.Field, ex.Message); }
        catch (DbUpdateConcurrencyException) { return Conflict("This video changed. Reload it and try again."); }
    }

    [HttpGet("{id:int}/playback"), HttpHead("{id:int}/playback")]
    public Task<IActionResult> Playback(int id, CancellationToken ct) => SendMedia(id, false, ct);

    [HttpGet("{id:int}/thumbnail")]
    public Task<IActionResult> Thumbnail(int id, CancellationToken ct) => SendMedia(id, true, ct);

    private async Task<IActionResult> SendMedia(int id, bool thumbnail, CancellationToken ct)
    {
        Response.Headers.CacheControl = "private, no-store";
        var media = await _videoService.MediaAsync(id, thumbnail, ct, ViewerId);
        if (media is not { } file) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(file.Path, file.ContentType, enableRangeProcessing: !thumbnail);
    }

    [HttpPost("{id:int}/views")]
    public async Task<IActionResult> View(int id, CancellationToken ct)
    {
        if (ViewerId is null && Request.Cookies.ContainsKey("mt-view-" + id))
            return Ok(new { counted = false });
        if (!await _videoService.CountViewAsync(id, ViewerId, ct)) return NotFound();
        if (ViewerId is null)
            Response.Cookies.Append("mt-view-" + id, "1", new CookieOptions
            {
                HttpOnly = true, Secure = Request.IsHttps, SameSite = SameSiteMode.Lax, MaxAge = TimeSpan.FromMinutes(30),
                Path = $"/api/videos/{id}/views"
            });
        return NoContent();
    }

    [Authorize, HttpPut("{id:int}/like")]
    public async Task<IActionResult> Like(int id, CancellationToken ct) =>
        await _videoService.SetLikeAsync(id, OwnerId, true, ct) ? NoContent() : NotFound();

    [Authorize, HttpDelete("{id:int}/like")]
    public async Task<IActionResult> Unlike(int id, CancellationToken ct) =>
        await _videoService.SetLikeAsync(id, OwnerId, false, ct) ? NoContent() : NotFound();

    [HttpGet("{id:int}/comments")]
    public Task<IReadOnlyList<CommentResponse>> Comments(int id, CancellationToken ct) =>
        _videoService.CommentsAsync(id, ct, ViewerId);

    [Authorize, HttpPost("{id:int}/comments")]
    public async Task<ActionResult<CommentResponse>> AddComment(int id, CommentRequest request, CancellationToken ct)
    {
        var comment = await _videoService.CommentAsync(id, OwnerId, request.Text, ct, request.ParentId);
        return comment is null ? NotFound() : StatusCode(StatusCodes.Status201Created, comment);
    }

    [Authorize, HttpPut("{id:int}/comments/{commentId:int}")]
    public async Task<IActionResult> EditComment(int id, int commentId, CommentRequest request, CancellationToken ct) =>
        await _videoService.EditCommentAsync(id, commentId, OwnerId, request.Text, ct) ? NoContent() : NotFound();

    [Authorize, HttpDelete("{id:int}/comments/{commentId:int}")]
    public async Task<IActionResult> DeleteComment(int id, int commentId, CancellationToken ct) =>
        await _videoService.DeleteCommentAsync(id, commentId, OwnerId, ct) ? NoContent() : NotFound();

    private ActionResult FieldError(string name, string message)
    {
        ModelState.AddModelError(name, message);
        return ValidationProblem(ModelState);
    }
}
