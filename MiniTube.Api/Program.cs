using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.EntityFrameworkCore;
using MiniTube.Api.Data;
using MiniTube.Api.Interfaces;
using MiniTube.Api.Services;
using Microsoft.AspNetCore.Identity;
using MiniTube.Api.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

var videoLimit = MediaStorage.VideoLimit(builder.Configuration);
var thumbnailLimit = MediaStorage.ThumbnailLimit(builder.Configuration);
builder.WebHost.ConfigureKestrel(options =>
    options.Limits.MaxRequestBodySize = videoLimit + thumbnailLimit + MediaStorage.MiB);
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
    options.MultipartBodyLengthLimit = Math.Max(videoLimit, thumbnailLimit));
builder.Services.AddSingleton<MediaStorage>();
builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();


var connectionString = builder.Configuration
    .GetConnectionString("MiniTubeConnection")
    ?? throw new InvalidOperationException(
        "MiniTubeConnection is not configured.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddScoped<IVideoService, VideoService>();
builder.Services.AddScoped<PlatformService>();
builder.Services.AddScoped<IUserService, UserService>();

builder.Services.AddScoped<
    IPasswordHasher<User>,
    PasswordHasher<User>>();

var signingKey = builder.Configuration["Jwt:SigningKey"];
if (string.IsNullOrEmpty(signingKey) || Encoding.UTF8.GetByteCount(signingKey) < 32)
    throw new InvalidOperationException("Configure Jwt:SigningKey with a random key of at least 32 bytes.");

var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
builder.Services.AddSingleton(new TokenService(key));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = TokenService.Issuer,
        ValidAudience = TokenService.Audience,
        IssuerSigningKey = key,
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateIssuerSigningKey = true,
        ValidateLifetime = true,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.Zero
    };
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var path = context.Request.Path.Value ?? "";
            if (!context.Request.Headers.ContainsKey("Authorization") &&
                (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method)) &&
                path.StartsWith("/api/videos/", StringComparison.OrdinalIgnoreCase) &&
                (path.EndsWith("/playback", StringComparison.OrdinalIgnoreCase) ||
                 path.EndsWith("/thumbnail", StringComparison.OrdinalIgnoreCase)))
                context.Token = context.Request.Cookies["mt-media"];
            return Task.CompletedTask;
        },
        OnTokenValidated = context =>
        {
            if (!int.TryParse(context.Principal?.FindFirst("sub")?.Value, out var id) || id <= 0)
                context.Fail("Invalid user identity.");
            return Task.CompletedTask;
        }
    };
});
builder.Services.AddAuthorization();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (!app.Environment.IsDevelopment()) app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
