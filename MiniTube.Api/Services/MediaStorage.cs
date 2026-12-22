namespace MiniTube.Api.Services;

public sealed class MediaStorage(IConfiguration configuration, IWebHostEnvironment environment, ILogger<MediaStorage> logger)
{
    public const long MiB = 1024 * 1024;
    public static long VideoLimit(IConfiguration config) => Limit(config, "VideoMaxMiB", 200);
    public static long ThumbnailLimit(IConfiguration config) => Limit(config, "ThumbnailMaxMiB", 5);

    private readonly string _root = Path.GetFullPath(
        configuration["Media:Directory"] ?? "App_Data/media", environment.ContentRootPath);

    private static long Limit(IConfiguration config, string name, int fallback)
    {
        var limit = config.GetValue("Media:" + name, fallback);
        return limit is >= 1 and <= 2048 ? limit * MiB :
            throw new InvalidOperationException("Media limits must be between 1 and 2048 MiB.");
    }

    public async Task<string> SaveAsync(IFormFile file, bool video, CancellationToken ct)
    {
        if (file.Length < 12 || file.Length > (video ? VideoLimit(configuration) : ThumbnailLimit(configuration)))
            throw new InvalidDataException("The selected file is empty or exceeds the upload limit.");

        await using var input = file.OpenReadStream();
        var header = new byte[12];
        await input.ReadExactlyAsync(header, ct);
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var valid = video
            ? extension == ".mp4" && header.AsSpan(4, 4).SequenceEqual("ftyp"u8)
            : extension switch
            {
                ".jpg" or ".jpeg" => header.AsSpan(0, 3).SequenceEqual(new byte[] { 255, 216, 255 }),
                ".png" => header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
                ".webp" => header.AsSpan(0, 4).SequenceEqual("RIFF"u8) && header.AsSpan(8, 4).SequenceEqual("WEBP"u8),
                _ => false
            };
        if (!valid)
            throw new InvalidDataException(video ? "Choose an MP4 video." : "Choose a JPEG, PNG or WebP image.");

        Directory.CreateDirectory(_root);
        var name = Guid.NewGuid().ToString("N") + extension;
        try
        {
            await using var output = new FileStream(Path.Combine(_root, name), FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 65536, FileOptions.Asynchronous);
            await output.WriteAsync(header, ct);
            await input.CopyToAsync(output, ct);
        }
        catch
        {
            Delete(name);
            throw;
        }
        return name;
    }

    public (string Path, string ContentType)? Resolve(string? name)
    {
        if (name is null || !Guid.TryParseExact(Path.GetFileNameWithoutExtension(name), "N", out _) ||
            name != Path.GetFileName(name))
            return null;

        var type = Path.GetExtension(name) switch
        {
            ".mp4" => "video/mp4",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => null
        };
        return type is null ? null : (Path.Combine(_root, name), type);
    }

    public void Delete(string? name)
    {
        if (Resolve(name) is not { } file)
            return;
        try { File.Delete(file.Path); }
        catch (IOException ex) { logger.LogWarning(ex, "Could not remove media {Name}", name); }
        catch (UnauthorizedAccessException ex) { logger.LogWarning(ex, "Could not remove media {Name}", name); }
    }
}
