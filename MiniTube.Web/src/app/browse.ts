import { DecimalPipe } from '@angular/common';
import { Component, DestroyRef, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, forkJoin, Observable, of, switchMap } from 'rxjs';
import { Api, User, Video, errorMessage } from './api';
import { Channel, Platform, categories, channelRoute } from './platform';
import { AgoPipe, Avatar, DurationPipe, Feedback, Icon } from './ui';

@Component({
  selector: 'mt-subscribe', imports: [Icon, RouterLink],
  template: `
    @if (api.session()?.user?.id !== channel().ownerId) {
      @if (api.session()) {
        <button type="button" class="button" [class.primary]="!subscribed()" [attr.aria-pressed]="subscribed()"
          [disabled]="busy()" (click)="change(false)">{{ subscribed() ? 'Subscribed' : 'Subscribe' }}</button>
        @if (subscribed()) {
          <button type="button" class="icon-button" [attr.aria-pressed]="notify()" aria-label="Channel notifications"
            [title]="notify() ? 'Turn off channel notifications' : 'Turn on channel notifications'" (click)="change(true)" [disabled]="busy()">
            <mt-icon [name]="notify() ? 'notifications_active' : 'notifications_off'" />
          </button>
        }
      } @else {
        <a class="button primary" routerLink="/login" [queryParams]="{next: router.url}">Sign in to subscribe</a>
      }
    }`
})
export class Subscribe {
  readonly channel = input.required<Channel>();
  readonly api = inject(Api);
  readonly router = inject(Router);
  private readonly platform = inject(Platform);
  private readonly feedback = inject(Feedback);
  private readonly local = signal<Channel | null>(null);
  readonly busy = signal(false);
  subscribed() { return (this.local()?.id === this.channel().id ? this.local() : this.channel())!.subscribed; }
  notify() { return (this.local()?.id === this.channel().id ? this.local() : this.channel())!.notify; }
  change(preference: boolean) {
    if (this.busy()) return;
    this.busy.set(true);
    const channel = { ...this.channel(), subscribed: this.subscribed(), notify: this.notify() };
    const request = preference ? this.platform.preference(channel) : this.platform.subscribe(channel);
    request.pipe(switchMap(() => forkJoin({
      channel: this.platform.find(channel.handle), subscriptions: this.platform.subscriptionsRequest()
    }))).subscribe({
      next: ({ channel: updated, subscriptions }) => {
        this.local.set(updated);
        this.platform.subscriptions.set(subscriptions);
        this.feedback.show(preference ? (updated.notify ? 'Channel notifications enabled.' : 'Channel notifications muted.')
          : (updated.subscribed ? 'Subscribed to ' + updated.name + '.' : 'Subscription removed.'));
        this.busy.set(false);
      },
      error: error => { this.feedback.show(errorMessage(error)); this.busy.set(false); }
    });
  }
}

@Component({
  selector: 'app-grid', imports: [DecimalPipe, RouterLink, AgoPipe, DurationPipe, Avatar, Icon],
  template: `
    <div class="video-grid" [class.result-grid]="list()">
      @for (video of videos(); track video.id) {
        <article class="video-card">
          <a class="thumbnail" [routerLink]="['/watch', video.id]" [attr.aria-label]="'Watch ' + video.title">
            @if (video.thumbnailUrl) { <img [src]="video.thumbnailUrl" alt="" loading="lazy"> }
            @else { <mt-icon name="play_circle" /> }
            @if (video.durationSeconds; as duration) { <span class="duration">{{ duration | duration }}</span> }
          </a>
          <div class="video-meta">
            @if (!list()) {
              <a [routerLink]="creator(video)" [attr.aria-label]="video.username"><mt-avatar [src]="video.avatarUrl" [name]="video.username" /></a>
            }
            <div class="video-info">
              <a class="video-title" [routerLink]="['/watch', video.id]">{{ video.title }}</a>
              <a class="muted creator" [routerLink]="creator(video)">{{ video.username }}</a>
              <div class="muted">{{ video.viewCount | number }} {{ video.viewCount === 1 ? 'view' : 'views' }} · {{ video.createdAtUtc | ago }}</div>
              @if (list() && video.description) { <p class="muted result-description">{{ video.description }}</p> }
            </div>
            <details class="card-menu" (keydown.escape)="$any($event.currentTarget).open = false">
              <summary class="icon-button" aria-label="Video options" title="Video options"><mt-icon name="more_vert" /></summary>
              <div class="popup">
                <a [routerLink]="['/watch', video.id]">Watch video</a>
                <button type="button" (click)="copy(video); $any($event.currentTarget).closest('details').open = false">Copy link</button>
              </div>
            </details>
          </div>
        </article>
      }
    </div>`
})
export class Grid {
  readonly videos = input.required<Video[]>();
  readonly list = input(false);
  private readonly feedback = inject(Feedback);
  creator(video: Video) { return video.channelHandle ? channelRoute(video.channelHandle) : '/creator/' + video.userId; }
  async copy(video: Video) {
    try {
      await navigator.clipboard.writeText(new URL('/watch/' + video.id, location.origin).href);
      this.feedback.show('Video link copied.');
    } catch { this.feedback.show('Could not copy the video link.'); }
  }
}

@Component({
  imports: [Grid, RouterLink, Avatar, Icon, Subscribe],
  template: `
    <section class="page browse-page">
      @if (mode === 'home' || mode === 'explore') {
        @if (mode === 'explore') { <h1>Explore</h1> } @else { <h1 class="sr-only">Home</h1> }
        <nav class="chips" aria-label="Video categories">
          @for (item of allCategories; track item) {
            <a class="chip" [class.selected]="category() === item" [routerLink]="[]" [queryParams]="{category: item || null}">
              {{ item || 'All' }}
            </a>
          }
        </nav>
      } @else if (mode === 'search') {
        <h1>Search results</h1>
        <p class="muted">Results for “{{ query() }}”</p>
        <div class="chips" aria-label="Result types">
          @for (item of filters; track item) { <button class="chip" [class.selected]="filter() === item" (click)="filter.set(item)">{{ item }}</button> }
        </div>
      } @else if (mode !== 'legacy') {
        <header class="section-heading">
          <h1>{{ libraryTitle }}</h1>
          @if (mode === 'history' && videos().length) {
            <button class="button secondary" (click)="clearHistory()"><mt-icon name="delete_sweep" /> Clear history</button>
          }
        </header>
      }
      @if (loading()) {
        <span class="sr-only" role="status">Loading videos</span>
        <div class="video-grid" aria-hidden="true">@for (key of [1,2,3,4,5,6]; track key) { <div class="skeleton"></div> }</div>
      } @else if (error()) { <div class="error" role="alert">{{ error() }} <button class="link-button" (click)="reload()">Retry</button></div> }
      @else {
        @if (mode === 'legacy' && legacyName()) { <h1>{{ legacyName() }}</h1> }
        @if (mode === 'search' && filter() !== 'Videos') {
          @for (channel of channels(); track channel.id) {
            <article class="search-channel">
              <a [routerLink]="channelRoute(channel.handle)"><mt-avatar [src]="channel.avatarUrl" [name]="channel.name" /></a>
              <div><a class="video-title" [routerLink]="channelRoute(channel.handle)">{{ channel.name }}</a>
                <p class="muted">@{{ channel.handle }} · {{ channel.subscriberCount }} subscribers</p>
                @if (channel.description) { <p class="muted result-description">{{ channel.description }}</p> }
              </div>
              <mt-subscribe [channel]="channel" />
            </article>
          }
        }
        @if (mode === 'history') {
          @for (video of videos(); track video.id) {
            <div class="history-row"><app-grid [videos]="[video]" [list]="true" />
              <button class="icon-button" aria-label="Remove from history" title="Remove from history" (click)="clearHistory(video.id)"><mt-icon name="close" /></button>
            </div>
          }
        } @else if (filter() !== 'Channels') { <app-grid [videos]="videos()" [list]="mode === 'search'" /> }
        @if (!hasResults()) {
          <div class="empty">
            <mt-icon [name]="mode === 'search' ? 'search_off' : 'video_library'" />
            <h2>{{ mode === 'search' ? 'No matching results' : mode === 'history' ? 'No watch history yet' : mode === 'liked'
              ? 'No liked videos yet' : mode === 'subscriptions' ? 'No videos from your subscriptions yet' : 'No videos here yet' }}</h2>
            <p class="muted">{{ mode === 'search' ? 'Try a different title, topic, or channel handle.' :
              mode === 'home' ? 'Publish a video to get the feed started.' : 'Discover videos and channels in Explore.' }}</p>
            <a class="button secondary" [routerLink]="mode === 'home' ? '/upload' : '/explore'">{{ mode === 'home' ? 'Upload a video' : 'Explore videos' }}</a>
          </div>
        }
      }
    </section>`
})
export class Browse {
  private readonly api = inject(Api);
  private readonly platform = inject(Platform);
  private readonly route = inject(ActivatedRoute);
  private readonly feedback = inject(Feedback);
  private readonly destroy = inject(DestroyRef);
  readonly mode = this.route.snapshot.data['mode'] ?? 'home';
  readonly libraryTitle = ({ history: 'Watch history', liked: 'Liked videos', subscriptions: 'Subscriptions' } as Record<string, string>)[this.mode];
  readonly allCategories = ['', ...categories];
  readonly filters = ['All', 'Videos', 'Channels'];
  readonly filter = signal('All');
  readonly videos = signal<Video[]>([]);
  readonly channels = signal<Channel[]>([]);
  readonly query = signal('');
  readonly category = signal('');
  readonly legacyName = signal('');
  readonly loading = signal(true);
  readonly error = signal('');
  readonly channelRoute = channelRoute;
  private readonly retry = signal(0);

  constructor() {
    this.route.queryParamMap.pipe(takeUntilDestroyed()).subscribe(params => {
      this.query.set(params.get('q') ?? '');
      this.category.set(params.get('category') ?? '');
      this.filter.set('All');
      this.reload();
    });
  }

  reload() {
    const generation = this.retry() + 1;
    this.retry.set(generation);
    this.loading.set(true);
    this.error.set('');
    const id = Number(this.route.snapshot.paramMap.get('id'));
    const request: Observable<{ videos: Video[]; channels: Channel[]; name: string | User }> = this.mode === 'search'
      ? forkJoin({ videos: this.api.videos(this.query()), channels: this.platform.search(this.query()), name: of('') })
      : this.mode === 'legacy' ? forkJoin({ videos: this.api.creatorVideos(id), channels: of([]), name: this.api.user(id) })
      : forkJoin({ videos: this.libraryTitle ? this.platform.library(this.mode) :
          this.api.videos('', this.category(), this.mode === 'explore' ? 'popular' : ''),
          channels: of([]), name: of('') });
    request.pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: result => {
        if (this.retry() !== generation) return;
        this.videos.set(result.videos); this.channels.set(result.channels);
        this.legacyName.set(typeof result.name === 'string' ? '' : result.name.username);
        this.loading.set(false);
      },
      error: error => { if (this.retry() === generation) { this.error.set(errorMessage(error)); this.loading.set(false); } }
    });
  }

  hasResults() {
    return this.filter() !== 'Channels' && this.videos().length > 0 ||
      this.filter() !== 'Videos' && this.channels().length > 0;
  }

  async clearHistory(id?: number) {
    if (!id && !await this.feedback.confirm('Clear watch history?', 'This removes all videos from your watch history.', 'Clear history')) return;
    this.platform.clearHistory(id).subscribe({
      next: () => {
        this.videos.update(videos => id ? videos.filter(v => v.id !== id) : []);
        this.feedback.show(id ? 'Removed from watch history.' : 'Watch history cleared.');
      },
      error: error => this.feedback.show(errorMessage(error))
    });
  }
}


