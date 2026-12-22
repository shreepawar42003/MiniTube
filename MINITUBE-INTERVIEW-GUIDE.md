# MiniTube V2 — Project handoff and interview study guide

## 1. What I built and why

MiniTube is a local video-sharing application. It connects two kinds of journeys through the same system. Viewers sign in, discover videos and channels, subscribe, watch, like, and comment. Creators set up a channel, publish videos, manage visibility, read and reply to comments, and see current activity in Creator Studio.

I used Angular 20 and TypeScript on the frontend, ASP.NET Core 10 and C# for the API, EF Core for database access, and SQL Server for persistence. The application stores video and image files on the server's local disk. SQL Server stores filenames, metadata, and user activity. The Angular development server runs on port 4200 and forwards same-origin API calls to the ASP.NET Core server on port 5167.

I developed this as a project with AI assistance. For an interview, I should claim the design decisions, debugging, testing, or implementation work I actually performed and can demonstrate. I can describe what the application does regardless of how individual lines were written.

### From the initial project to V2

- The initial API already had user registration and basic video CRUD. Video ownership on write requests relied on a user ID passed by the client, and videos were represented by external URLs.
- V1 introduced JWT identity and server-side ownership checks, an Angular application, multipart uploads, local media storage, byte-range playback, search, likes, comments, views, and a My Videos page.
- V2 separated accounts from public creator channels. It added unique handles, channel images, subscriptions, notification preferences, persistent notifications, public and private videos, comment replies, watch history, creator analytics, channel customization, and a responsive redesign.
- Existing videos can still appear under the account username until their owners create channels. V2's additive migration preserved the earlier video records and files.

## 2. How the backend is organized

~~~text
Angular route and component
    -> API client / HttpClient
    -> Angular proxy in local development
    -> ASP.NET Core routing, authentication, authorization, model binding
    -> controller action and request DTO
    -> UserService / VideoService / PlatformService
    -> EF Core AppDbContext -> SQL Server
    -> MediaStorage -> local disk, when a request involves files
    -> response DTO / HTTP status / file response
    -> Angular updates the screen
~~~

| Location | Responsibility | What to pay attention to |
| --- | --- | --- |
| MiniTube.Api/Program.cs | Registers dependencies and sets up the HTTP pipeline | Connection string and signing key configuration, EF Core registration, upload limits, JWT validation, authentication before authorization, controller mapping |
| MiniTube.Api/Controllers/UsersController.cs | Registration, login, logout, and limited public user information | Request binding, HTTP statuses, media cookie issued on login, public DTO versus private identity data |
| MiniTube.Api/Controllers/VideosController.cs.cs and VideosController.Media.cs | Video CRUD, feed, uploads, playback, comments, likes, and views | Two partial files contribute to one controller. Find the exact endpoint and follow the service call before reading the next action |
| MiniTube.Api/Controllers/PlatformController.cs | Channels, subscriptions, notifications, account details, history removal, and Studio comments | Extracting the current user from validated claims and passing it to the service |
| MiniTube.Api/Services/UserService.cs and TokenService.cs | Registration, password verification, and token issuance | Normalized email, ASP.NET Core password hashing, optional rehash, JWT claims and expiry |
| MiniTube.Api/Services/VideoService.cs, VideoService.Media.cs, and VideoService.Library.cs | Video business rules, visibility, social actions, history, and Studio metrics | Read projection, ownership predicates, transaction boundaries, file cleanup, and database aggregation |
| MiniTube.Api/Services/PlatformService.cs | Channel operations, subscription state, notifications, and creator activity | Unique handles, scoped updates, deduplication keys, and notification audience |
| MiniTube.Api/Services/MediaStorage.cs | Validates, stores, resolves, and deletes local media | Size and signature checks, server-generated filenames, bounded copying, storage outside the public web root |
| MiniTube.Api/Data/AppDbContext.cs and AppDbContext.Platform.cs | EF Core entity mapping | Foreign keys, uniqueness, composite keys, and delete behavior |
| MiniTube.Api/DTOs/Request and DTOs/Response | Public API input and output shapes | Data annotations and validation. Public responses omit password hashes and private account information |
| MiniTube.Api/Migrations | Versioned database schema changes | Read InitialCreate, MediaAndEngagement, then CreatorPlatform. The snapshot records the model EF uses when generating the next migration |

A controller translates HTTP into a service call and chooses the HTTP response. A service owns rules such as who may edit a video and when to create a notification. EF Core lets the service express database queries with LINQ. A DTO defines the shape of a request or response independently of the database model. There is no separate repository layer. The services use the scoped DbContext directly.

## 3. Data model I should be able to draw

| Entity | Relationships and constraints | Purpose |
| --- | --- | --- |
| User | Unique normalized email. One user can own many videos and at most one channel | Private account identity, password hash, and account creation date |
| Channel | Unique owner ID and unique normalized handle | Public creator identity, name, description, avatar, and banner |
| Video | Owned by a user. The user relationship connects the video to the current channel | Title, description, visibility, category, timestamps, views, media filenames, and optional duration. Older records may have an external URL |
| Subscription | Composite key of channel ID and subscriber ID | One subscription per viewer and channel, with a flag for publication notifications |
| VideoLike | Composite key of video ID and user ID | One like per viewer and video |
| VideoComment | Video ID, author user ID, and optional parent comment ID | Comments and one level of replies. The service checks that a reply's parent is a top-level comment on the same video |
| Notification | Recipient, actor, event kind, and related resource IDs. Unique recipient/event key | Persistent activity with a read flag. The unique key helps prevent duplicate notifications for the same event |
| WatchHistory | Composite key of user ID and video ID | Most recent watch timestamp for each signed-in user and video |

Practice explaining the difference between an application-level check and a database constraint. Checking whether a handle or like already exists gives a useful response in normal use. A unique index or composite primary key still protects the table if two concurrent requests both pass the check. Follow the duplicate-error handling to see what each caller actually receives.

## 4. Six flows to trace line by line

### A. Signup, login, and authorization

Start with MiniTube.Web/src/app/account.ts and api.ts. Continue through UsersController, UserService, TokenService, and Program.cs.

1. The Angular reactive form collects credentials and checks fields such as email, password length, and password confirmation. The confirmation value belongs to the frontend.
2. Registration sends POST /api/users. The API binds a CreateUserRequest and validates it. UserService trims and normalizes email, checks for a duplicate, hashes the password through ASP.NET Core's password hasher, and inserts a User. A unique index also guards against concurrent duplicate registrations.
3. Login sends POST /api/users/login. The service loads the user by email and verifies the submitted password against PasswordHash. It can update older hashes when the password hasher requests a rehash.
4. TokenService issues a signed JWT with the user ID as the subject claim and a one-hour expiry. The API validates the signature, issuer, audience, expiry, and expected subject before accepting it.
5. The frontend stores the session in sessionStorage and sends the bearer token on API calls. The Angular guard controls navigation while the backend enforces authorization independently.
6. A protected controller gets identity from the authenticated subject claim. A service query can then require both the resource ID and the owner ID. A redirect, hidden button, or ID in a form provides no backend authorization by itself.
7. Logout clears the browser session and requests deletion of the media cookie. An issued bearer token has its own expiry. This implementation does not maintain a token revocation list.

Interview question: What happens if Rahul is signed in but changes the URL or request body to point at Shree's video? Explain the resource ownership lookup and why valid authentication alone is insufficient.

### B. Creating and customizing a channel

Trace channel.ts -> platform.ts -> PlatformController.Save -> PlatformService.SaveAsync -> Channel mapping.

1. The frontend checks handle availability after a short debounce and previews image files. It submits fields and optional files using FormData.
2. The API binds ChannelRequest, derives the owner from JWT, normalizes the handle, and checks creation or update rules.
3. MediaStorage validates and stores avatar and banner files. EF Core saves the public channel fields and filenames.
4. Unique indexes enforce one channel per account and one record per normalized handle. An existing channel update loads by authenticated owner ID.
5. The public channel page fetches the channel by handle and loads public videos for that owner. The UI shows creator controls to the owner and subscription controls to viewers.

Interview question: Why are User and Channel separate? A viewer needs an identity to interact without having to create a public creator profile. An account email and password hash are private even when the account owns a public channel.

### C. Uploading and publishing a video

Trace Editor in studio.ts -> POST /api/videos/upload -> VideosController.Media -> VideoService.UploadAsync -> MediaStorage.

1. Editor collects title, description, category, visibility, MP4, and thumbnail. It uses browser object URLs to preview files and reads media metadata for an optional duration overlay.
2. Angular sends multipart FormData and renders upload progress from HTTP events. The form keeps its values when a recoverable request fails.
3. ASP.NET Core binds the form to VideoUploadRequest. Request and file limits are configurable. The service requires a channel for new publishing and checks required files.
4. MediaStorage checks the extension and expected header bytes, generates a server-side filename, and copies the content to local disk. File header checks identify common formats and do not prove a video is decodable or scan it for malware.
5. EF Core stores the metadata and file references. A public video can produce publication notifications for subscribers who opted in. Related SQL changes are made under a transaction.
6. Filesystem operations and SQL transactions have different failure modes. The service compensates by deleting newly written files when persistence fails. This is best-effort cleanup. It does not make SQL and disk a single atomic store.

Interview question: Why use multipart for the upload and store file references in SQL Server? Compare reading and updating metadata with serving potentially large file bytes. Explain that the local-disk choice was appropriate for a single-machine project.

### D. Watching, seeking, and private media

Trace watch.ts -> GET /api/videos/{id} -> VideoService.WatchAsync -> GET /api/videos/{id}/playback -> SendMedia.

1. The metadata query returns a projected DTO. Visible(viewer) filters private records to their owner. The public feed and public channel queries only return public videos.
2. The HTML video element fetches media separately from Angular's HttpClient. The interceptor can attach a bearer token to HttpClient requests. Native media requests rely on an HTTP-only media cookie issued at login, which the JWT handler accepts only for the video playback and thumbnail routes.
3. The media service checks ownership or public visibility again before resolving the stored filename. The controller returns a physical file response with range processing enabled for playback.
4. A browser seeking within a clip can send a Range header. The tested behavior was a 206 Partial Content response containing the requested bytes. This application serves one uploaded MP4 and does not make adaptive bitrate renditions.
5. Playback start triggers a separate view request. Signed-in history records the latest watch timestamp. Repeat plays within the simplified 30-minute window should not add another view under ordinary use. Anonymous browsers use a scoped cookie. Clearing history also clears that viewer's timestamp.

Interview question: Why protect media separately from metadata? Explain what would happen if someone could request a private playback URL directly. Point to the actual authorization predicate inside the media lookup.

### E. Subscriptions, likes, comments, and notifications

Trace a viewer action from browse.ts or watch.ts to the controller, then through PlatformService or VideoService.

1. Subscribe and like have distinct add and remove endpoints. When adding, the service checks for an existing relationship and uses a database key to prevent duplicates under concurrency. A creator cannot subscribe to their own channel.
2. Comments validate text length and reject blank content. A reply references the parent ID. The service verifies the parent belongs to the same video and is top level. Ownership controls comment editing and deletion.
3. The service records eligible events as Notification rows. The types are Subscriber, Like, Comment, Reply, and Publication. The recipient differs by event. The video owner receives a new comment notification, while the parent comment author receives a reply notification.
4. Notifications exclude self-actions. Stable event keys reduce duplicates when likes or subscriptions are toggled. A new comment uses its own identifier.
5. The Angular shell polls about every 15 seconds while signed in. The API scopes the inbox and read updates to the recipient. Refreshing the page preserves read state because it lives in SQL Server.

Interview question: What is the tradeoff between polling and pushing notifications? Polling is simpler here but delays delivery and generates requests even when there are no updates. Explain the actual choice before discussing SignalR or asynchronous messaging.

### F. Creator Studio, search, and libraries

Trace studio.ts and platform.ts -> GET /api/videos/studio -> VideoService.SummaryAsync. Compare it with BrowseAsync and LibraryAsync.

- Studio uses real counts from SQL Server for subscribers, uploads, views, likes, and comments. It also loads recent uploads, top videos, recent comments, and activity. The content table shows each video's visibility and metrics.
- Public search matches video title, description, creator name, or handle. The Angular search screen combines video and channel results and provides debounced suggestions. This is SQL-backed substring search.
- Subscriptions, Liked Videos, and Watch History query the current user's actual relationships. SQL performs the filtering. The frontend renders results and empty states.
- Review where AsNoTracking, Select, OrderBy, Take, ToListAsync, and cancellation tokens appear. Distinguish an IQueryable that describes SQL work from an awaited execution that actually sends the query.

## 5. How to navigate the Angular code

| File | What to read |
| --- | --- |
| app.routes.ts | Route-to-screen mapping, signed-in guards, and the public @handle matcher |
| app.ts and app.html | Layout, search suggestions, navigation, inbox polling, profile menu, and shared dialog host |
| api.ts | Session state, login, bearer interceptor, video calls, and general API error handling |
| platform.ts | Channel, subscription, notification, history, settings, and Studio API calls |
| account.ts | Reactivity, validation, signup, login, and redirect after authentication |
| browse.ts | Feed, category filters, search, viewer libraries, video cards, and subscription control |
| channel.ts | Public channel and channel creation/customization forms |
| studio.ts | Studio dashboard, content management, comment replies, upload, and editing |
| watch.ts | Playback, views, likes, selected channel, related videos, and threaded comments |
| ui.ts and styles.css | Field errors, server error mapping, inline feedback, dialogs, toasts, and responsive styling |

## 6. What was verified and what remains to learn

Both the Angular and .NET builds passed. The CreatorPlatform migration was applied to the existing local SQL Server database. A two-account browser run verified registration and inline validation, channel creation and image upload, public and private publishing, discovery by name and handle, subscriptions, byte-range playback and seeking, likes, comments and replies, notification read-state persistence, Studio counts, and checks against cross-account editing and private playback. The UI was inspected and captured at desktop, laptop, tablet, and mobile widths.

This is a local prototype. File storage is on one machine. Search uses SQL queries. Notifications are polled. Password recovery is not a public feature. Views use a simplified time window rather than fraud-resistant analytics. There is no transcoding pipeline, object storage, CDN, or distributed architecture. The two-account test is functional evidence for the exercised paths. It is not a load test or comprehensive security audit.

## 7. What to say in an interview

### A 30-second introduction

> MiniTube is a video-sharing application I built with Angular, ASP.NET Core, EF Core, and SQL Server. It supports public creator channels, video uploads and playback, subscriptions, and a Creator Studio backed by real data. I built it with AI assistance and used it to study how frontend actions reach API controllers, business logic, and the database. The part I can explain in the most depth is the lifecycle of a video from upload through owner-only playback.

### My strongest module to study and demonstrate

**Video upload, visibility, and playback** is the best lead topic if I can explain it and reproduce it myself. It connects UI validation, multipart uploads, JWT authentication, ownership checks, SQL metadata, file handling, and HTTP byte ranges in one story.

> I focused most on the video lifecycle. An authenticated creator uploads an MP4 and thumbnail as multipart form data. The server validates the files, generates filenames, stores the bytes on disk, and saves metadata in SQL Server. The watch page retrieves metadata separately from the media file. Both paths check visibility, so another signed-in user cannot play a private video by guessing its URL. We verified that with two accounts and checked that the server returns a byte range for seeking. I chose local storage for this version because it runs on one machine. If I had to scale it, I would first revisit storage, background processing, and media delivery.

Use “focused most” after I have actually spent that time studying, testing, or improving the feature. If asked what I personally changed, name a concrete piece of work I can show, such as adding a validation case, tracing the private media check, or debugging an upload. I should never invent production users, throughput numbers, a cloud deployment, or a feature I did not implement.

### Backup interview topic

**Subscriptions and persistent notifications** works well if the interviewer wants a database or consistency discussion. Draw User, Channel, Subscription, and Notification. Explain the subscription composite key, duplicate event key, recipient-based filtering, when SQL changes are committed together, and why the local version polls.

### Questions to rehearse

1. What is the difference between authentication and resource authorization in MiniTube?
2. Which logic belongs in a controller, a service, and an EF Core mapping?
3. Why use a request and response DTO instead of returning User directly?
4. What happens if two viewers send the same like at the same time?
5. Why does the media endpoint verify the owner again?
6. What does 206 Partial Content mean and how did we test it?
7. What happens when SQL fails after a file was written to disk?
8. Why does creating a channel require a unique constraint even with an availability check?
9. Why can clearing history affect the simplified view count?
10. How would I evolve storage, processing, search, and notifications if usage grew, and what evidence would justify each change?

## 8. Prompt to paste into a new ChatGPT chat

> Be my backend mentor and mock interviewer. The attached MiniTube study guide describes my actual Angular 20, ASP.NET Core 10, EF Core, and SQL Server project. I will paste one current source file or method at a time. Treat the source I supply as authoritative. Ask me for referenced files when you need them instead of assuming their contents.
>
> Start with MiniTube.Api/Program.cs. Explain each meaningful line or block, including C# syntax I should know, what happens at runtime, and what the application would lose if the block were removed. Separate local configuration and startup behavior from what runs for each request. Trace one actual request at a time through the controller, DTO, service, DbContext and response. Explain where SQL executes and where access is checked.
>
> Use the order Program.cs, signup and login, EF Core mappings and migrations, channel creation, upload, private playback, then likes, comments, notifications, history, and Studio. After each module, ask me to explain it back in my own words. Give me three interview questions, one failure scenario, and one small exercise I can reproduce locally. Correct my answers before moving on.
>
> Help me build an honest interview story about the module I understand most deeply. Use the upload-to-private-playback flow as our starting candidate. Once I can walk through the real code and defend its tradeoffs, bridge from the current local design to deeper system design. Teach object storage, background processing, transcoding, CDNs, caching, queues, idempotency, SQL indexing, and observability as possible evolutions. Clearly identify which parts exist today and which are future designs.
>
> I will only share source files and redacted configuration. Never ask me to paste User Secrets, passwords, connection-string credentials, JWT signing keys, or active tokens.
