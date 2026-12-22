using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniTube.Api.DTOs.Request;
using MiniTube.Api.DTOs.Response;
using MiniTube.Api.Services;

namespace MiniTube.Api.Controllers;

[ApiController, Route("api")]
public sealed class PlatformController(PlatformService platform) : ControllerBase
{
    private int? Viewer => int.TryParse(User.FindFirstValue("sub"), out var id) ? id : null;
    private int Owner => Viewer!.Value;

    [HttpGet("channels/{handle}")]
    public async Task<ActionResult<ChannelResponse>> Channel(string handle, CancellationToken ct) =>
        await platform.ByHandleAsync(handle, Viewer, ct) is { } channel ? Ok(channel) : NotFound();

    [HttpGet("channels")]
    public Task<IReadOnlyList<ChannelResponse>> Search(string? search, CancellationToken ct) =>
        platform.SearchAsync(search ?? "", Viewer, ct);

    [Authorize, HttpGet("channels/mine")]
    public async Task<IActionResult> Own(CancellationToken ct) => Ok(await platform.OwnAsync(Owner, ct));

    [Authorize, HttpGet("channels/available")]
    public async Task<IActionResult> Available(string handle, CancellationToken ct) =>
        Ok(new { available = await platform.AvailableAsync(handle, Owner, ct) });

    [Authorize, HttpPost("channels"), HttpPut("channels/mine")]
    public async Task<IActionResult> Save([FromForm] ChannelRequest request, CancellationToken ct)
    {
        try { return Ok(await platform.SaveAsync(request, Owner,
            HttpMethods.IsPost(Request.Method), ct)); }
        catch (PlatformInputException error)
        {
            ModelState.AddModelError(error.Field, error.Message);
            return ValidationProblem(ModelState);
        }
        catch (DbUpdateConcurrencyException) { return Conflict("The channel changed. Reload it and try again."); }
    }

    [HttpGet("channels/{id:int}/{kind:regex(^(avatar|banner)$)}/{name}")]
    public async Task<IActionResult> Image(int id, string kind, string name, CancellationToken ct)
    {
        var image = await platform.ImageAsync(id, kind == "banner", name, ct);
        if (image is not { } file || !System.IO.File.Exists(file.Path)) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(file.Path, file.ContentType);
    }

    [Authorize, HttpPut("channels/{id:int}/subscribe")]
    public async Task<IActionResult> Subscribe(int id, CancellationToken ct) =>
        await platform.SubscribeAsync(id, Owner, ct) ? NoContent() : NotFound();

    [Authorize, HttpDelete("channels/{id:int}/subscribe")]
    public async Task<IActionResult> Unsubscribe(int id, CancellationToken ct)
    {
        await platform.UnsubscribeAsync(id, Owner, ct);
        return NoContent();
    }

    [Authorize, HttpPut("channels/{id:int}/preference")]
    public async Task<IActionResult> Preference(int id, NotificationPreference request, CancellationToken ct) =>
        await platform.PreferenceAsync(id, Owner, request.Notify, ct) > 0 ? NoContent() : NotFound();

    [Authorize, HttpGet("subscriptions")]
    public Task<IReadOnlyList<ChannelResponse>> Subscriptions(CancellationToken ct) => platform.SubscriptionsAsync(Owner, ct);

    [Authorize, HttpGet("notifications")]
    public Task<object> Notifications(CancellationToken ct) => platform.InboxAsync(Owner, ct);

    [Authorize, HttpPut("notifications/{id:int}/read"), HttpPut("notifications/read")]
    public async Task<IActionResult> Read(int? id, CancellationToken ct)
    {
        await platform.MarkReadAsync(Owner, id, ct);
        return NoContent();
    }

    [Authorize, HttpDelete("history/{id:int}"), HttpDelete("history")]
    public async Task<IActionResult> ClearHistory(int? id, CancellationToken ct)
    {
        await platform.RemoveHistoryAsync(Owner, id, ct);
        return NoContent();
    }

    [Authorize, HttpGet("studio/comments")]
    public Task<IReadOnlyList<StudioComment>> StudioComments(CancellationToken ct) => platform.StudioCommentsAsync(Owner, 100, ct);

    [Authorize, HttpGet("account")]
    public async Task<IActionResult> Account(CancellationToken ct) => Ok(await platform.AccountAsync(Owner, ct));
}

