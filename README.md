# MiniTube

MiniTube is a local video-sharing platform built with Angular 20, ASP.NET Core 10, EF Core, and SQL Server. Accounts can watch and interact before creating a channel. Creators can publish public or private MP4s, customize their channels, and manage their videos and comments in Creator Studio.

## Run locally

Use .NET 10 SDK, EF Core 10 CLI, SQL Server, and an Angular 20-compatible Node.js version. From this solution folder, use PowerShell.

Keep `ConnectionStrings:MiniTubeConnection` in .NET User Secrets. For a new setup, use your local server and database names. The example uses Windows authentication.

```powershell
dotnet user-secrets set "ConnectionStrings:MiniTubeConnection" "Server=localhost\MSSQLSERVER23;Database=MiniTubeLearningDb;Integrated Security=True;TrustServerCertificate=True" --project MiniTube.Api
$miniTubeKey = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
dotnet user-secrets set "Jwt:SigningKey" $miniTubeKey --project MiniTube.Api
Remove-Variable miniTubeKey
```

Keep the existing signing key when upgrading. Stop any older API instance before restarting with the new build.

```powershell
dotnet ef database update --project MiniTube.Api -- --environment Development
dotnet run --project MiniTube.Api --launch-profile http
```

In a second PowerShell terminal, from the solution folder:

```powershell
cd MiniTube.Web
npm ci
npm start
```

Run `npm ci` only for a fresh install or after dependency changes, with the Angular server stopped. Open [MiniTube](http://localhost:4200). The Angular proxy forwards same-origin API and media requests to port 5167.

## Local behavior

- Existing video records remain public. Legacy uploads appear under the creator's username until the owner creates a channel. New uploads require a channel.
- Media lives in `MiniTube.Api/App_Data/media` by default. Back up that directory with SQL Server. Configure storage and limits using `Media:Directory`, `Media:VideoMaxMiB`, and `Media:ThumbnailMaxMiB`. The defaults are 200 MiB for MP4s and 5 MiB for JPEG, PNG, or WebP images. Use a browser-compatible MP4.
- View counting starts when playback begins. Signed-in viewers count again after 30 minutes without watching the same video. Clearing watch history also clears that viewer's timestamp. Anonymous browsers use a 30-minute, video-specific cookie.
- The notification bell polls every 15 seconds. Comments support one level of replies. Studio shows current totals from SQL Server.
- Duration overlays use browser metadata collected when uploading. Older uploads and clips without readable metadata may have no overlay.

## Verify

Build the backend with `dotnet build MiniTube.slnx` and the frontend with `npm run build` from `MiniTube.Web`. Use two separate browser profiles to test channel creation, upload, subscription, likes, comments, replies, and notification read state. Check that the second account cannot watch or manage the first account's private videos.

