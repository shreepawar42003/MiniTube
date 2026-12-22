import { DatePipe, DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, forkJoin, of, switchMap } from 'rxjs';
import { Api, Video, VideoComment, errorMessage } from './api';
import { Subscribe } from './browse';
import { Channel, Platform, channelRoute } from './platform';
import { AgoPipe, Avatar, DurationPipe, Feedback, FieldError, Icon } from './ui';

@Component({
  imports: [DatePipe, DecimalPipe, NgTemplateOutlet, ReactiveFormsModule, RouterLink, Subscribe, AgoPipe, Avatar, DurationPipe, Icon, FieldError],
  template: `
    @if (loading()) { <p class="status" role="status">Loading video…</p><div class="skeleton watch-skeleton"></div> }
    @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
    @if (video(); as item) {
      <div class="watch-layout">
        <section>
          <video class="player" [src]="item.videoUrl" [attr.poster]="item.thumbnailUrl" aria-label="Video player"
            controls playsinline preload="metadata" (playing)="played(item)" (error)="playbackError.set(true)"></video>
          @if (playbackError()) { <p class="error" role="alert">This video could not be played.</p> }
          <h1>{{ item.title }}</h1>
          <div class="watch-meta">
            <div class="channel-actions">
              <a class="channel" [routerLink]="creator(item)">
                <mt-avatar [src]="item.avatarUrl" [name]="item.username" />
                <span>{{ item.username }}<small class="muted">{{ subscribers(item) | number }} {{ subscribers(item) === 1 ? 'subscriber' : 'subscribers' }}</small></span>
              </a>
              @if (channel(); as creatorChannel) { <mt-subscribe [channel]="creatorChannel" /> }
            </div>
            <div class="row-actions">
              @if (api.session()) {
                <button type="button" class="button secondary" [attr.aria-pressed]="item.liked" (click)="toggleLike(item)" [disabled]="liking()">
                  <mt-icon name="thumb_up" /> {{ item.likeCount | number }}
                  <span class="sr-only">{{ item.liked ? 'Remove like' : 'Like video' }}</span>
                </button>
              } @else {
                <a class="button secondary" routerLink="/login" [queryParams]="{next: '/watch/' + item.id}"><mt-icon name="thumb_up" /> Sign in to like</a>
              }
              <button class="button secondary" type="button" (click)="share(item)" [disabled]="item.isPrivate"><mt-icon name="share" /> Share</button>
            </div>
          </div>
          <div class="description">
            <strong>{{ item.viewCount | number }} {{ item.viewCount === 1 ? 'view' : 'views' }} · {{ item.createdAtUtc | date:'mediumDate' }}</strong>
            @if (item.isPrivate) { <span class="private-label">Private</span> }
            @if (item.description) {
              <p [class.clamped]="!expanded()">{{ item.description }}</p>
              @if (item.description.length > 120 || item.description.includes('\n')) {
                <button class="link-button" type="button" [attr.aria-expanded]="expanded()" (click)="expanded.set(!expanded())">{{ expanded() ? 'Show less' : 'Show more' }}</button>
              }
            }
          </div>
          <section class="comments">
            <h2>{{ comments().length }} {{ comments().length === 1 ? 'comment' : 'comments' }}</h2>
            @if (api.session()) {
              <form (submit)="$event.preventDefault(); post(item)">
                <label for="comment">Add a comment</label>
                <textarea id="comment" [formControl]="draft" maxlength="1000" rows="2"></textarea>
                <mt-field-error [control]="draft" label="Comment" />
                <button class="button primary" [disabled]="posting()">Comment</button>
              </form>
            } @else { <p><a routerLink="/login" [queryParams]="{next: '/watch/' + item.id}">Sign in to comment</a></p> }
            @if (commentError()) { <p class="error" role="alert">{{ commentError() }}</p> }
            @for (comment of roots(); track comment.id) {
              <ng-container [ngTemplateOutlet]="commentRow" [ngTemplateOutletContext]="{ $implicit: comment }" />
              @for (reply of replies(comment.id); track reply.id) {
                <div class="thread-reply"><ng-container [ngTemplateOutlet]="commentRow" [ngTemplateOutletContext]="{ $implicit: reply }" /></div>
              }
            } @empty { <p class="muted">No comments yet.</p> }
            <ng-template #commentRow let-comment>
              <article class="comment" [id]="'comment-' + comment.id">
                <mt-avatar [src]="comment.avatarUrl" [name]="comment.username" />
                <div>
                  <strong>{{ comment.username }}</strong><span class="muted"> · {{ comment.createdAtUtc | ago }}</span>
                  <p>{{ comment.text }}</p>
                  <div class="row-actions">
                    @if (api.session() && !comment.parentId) { <button class="link-button" (click)="openEditor(comment, false)">Reply</button> }
                    @if (api.session()?.user?.id === comment.userId) {
                      <button class="link-button" (click)="openEditor(comment, true)">Edit</button>
                      <button class="link-button" (click)="remove(item, comment)">Delete</button>
                    }
                  </div>
                  @if (editor()?.id === comment.id) {
                    <form (submit)="$event.preventDefault(); post(item, comment)">
                      <label>{{ editor()?.edit ? 'Edit comment' : 'Write a reply' }}
                        <textarea [formControl]="response" rows="2" maxlength="1000"></textarea>
                        <mt-field-error [control]="response" [label]="editor()?.edit ? 'Comment' : 'Reply'" />
                      </label>
                      <div class="row-actions"><button class="button primary" [disabled]="posting()">{{ editor()?.edit ? 'Save' : 'Reply' }}</button>
                        <button type="button" class="button secondary" (click)="editor.set(null)">Cancel</button></div>
                    </form>
                  }
                </div>
              </article>
            </ng-template>
          </section>
        </section>
        <aside class="related">
          <h2>More to watch</h2>
          @for (other of related(); track other.id) {
            <a class="related-video" [routerLink]="['/watch', other.id]">
              <span class="thumbnail">
                @if (other.thumbnailUrl) { <img [src]="other.thumbnailUrl" alt="" loading="lazy"> }
                @else { <mt-icon name="play_circle" /> }
                @if (other.durationSeconds; as duration) { <span class="duration">{{ duration | duration }}</span> }
              </span>
              <span><strong>{{ other.title }}</strong><small class="muted creator">{{ other.username }}</small>
                <small class="muted">{{ other.viewCount | number }} {{ other.viewCount === 1 ? 'view' : 'views' }}</small></span>
            </a>
          } @empty { <p class="muted">More uploads will appear here.</p> }
        </aside>
      </div>
    }`
})
export class Watch {
  readonly api = inject(Api);
  private readonly platform = inject(Platform);
  private readonly destroy = inject(DestroyRef);
  private readonly route = inject(ActivatedRoute);
  private readonly feedback = inject(Feedback);
  readonly video = signal<Video | null>(null);
  readonly channel = signal<Channel | null>(null);
  readonly comments = signal<VideoComment[]>([]);
  readonly related = signal<Video[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly commentError = signal('');
  readonly playbackError = signal(false);
  readonly liking = signal(false);
  readonly posting = signal(false);
  readonly expanded = signal(false);
  readonly editor = signal<{ id: number; edit: boolean } | null>(null);
  readonly draft = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(1000)] });
  readonly response = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(1000)] });
  private counted = false;

  constructor() {
    this.route.paramMap.pipe(switchMap(params => {
      const id = Number(params.get('id'));
      this.video.set(null); this.channel.set(null); this.loading.set(true); this.error.set('');
      this.commentError.set(''); this.playbackError.set(false); this.liking.set(false); this.posting.set(false);
      this.expanded.set(false); this.counted = false; this.draft.reset(); this.editor.set(null);
      return forkJoin({
        video: this.api.video(id),
        comments: this.api.comments(id).pipe(catchError(error => {
          this.commentError.set(errorMessage(error)); return of([]);
        })),
        related: this.api.videos().pipe(catchError(() => of([])))
      }).pipe(catchError(error => { this.error.set(errorMessage(error)); return of(null); }));
    }), takeUntilDestroyed()).subscribe(result => {
      this.loading.set(false);
      if (!result) return;
      const video = result.video;
      this.video.set(video); this.comments.set(result.comments);
      this.related.set(result.related.filter(item => item.id !== video.id).slice(0, 10));
      if (video.channelHandle) this.platform.find(video.channelHandle).pipe(takeUntilDestroyed(this.destroy)).subscribe({
        next: channel => { if (this.video()?.id === video.id) this.channel.set(channel); }, error: () => {}
      });
      const fragment = this.route.snapshot.fragment;
      if (fragment) requestAnimationFrame(() => document.getElementById(fragment)?.scrollIntoView({ block: 'center' }));
    });
  }

  roots() { return this.comments().filter(comment => comment.parentId === null); }
  replies(id: number) { return this.comments().filter(comment => comment.parentId === id).reverse(); }
  creator(video: Video) { return video.channelHandle ? channelRoute(video.channelHandle) : '/creator/' + video.userId; }
  subscribers(video: Video) {
    const channel = this.channel();
    if (!channel || !this.api.session()) return channel?.subscriberCount ?? video.subscriberCount;
    return this.platform.subscriptions().find(item => item.id === channel.id)?.subscriberCount ??
      (channel.subscriberCount - Number(channel.subscribed));
  }

  played(video: Video) {
    if (this.counted) return;
    this.counted = true;
    this.api.view(video.id).pipe(switchMap(() => this.api.video(video.id)), takeUntilDestroyed(this.destroy)).subscribe({
      next: updated => this.video.update(item => item?.id === updated.id ? { ...item, viewCount: updated.viewCount } : item),
      error: () => { if (this.video()?.id === video.id) this.counted = false; }
    });
  }

  async share(video: Video) {
    try {
      await navigator.clipboard.writeText(new URL('/watch/' + video.id, location.origin).href);
      this.feedback.show('Video link copied.');
    } catch { this.feedback.show('Could not copy the video link.'); }
  }

  toggleLike(video: Video) {
    if (this.liking()) return;
    this.liking.set(true);
    this.api.like(video.id, !video.liked).pipe(switchMap(() => this.api.video(video.id)), takeUntilDestroyed(this.destroy)).subscribe({
      next: updated => { if (this.video()?.id === video.id) { this.video.set(updated); this.liking.set(false); } },
      error: error => { if (this.video()?.id === video.id) { this.feedback.show(errorMessage(error)); this.liking.set(false); } }
    });
  }

  openEditor(comment: VideoComment, edit: boolean) {
    this.editor.set({ id: comment.id, edit });
    this.response.reset(edit ? comment.text : '');
  }

  post(video: Video, target?: VideoComment) {
    const input = target ? this.response : this.draft;
    input.markAsTouched();
    if (!input.value.trim()) input.setErrors({ required: true });
    if (input.invalid || this.posting()) return;
    this.posting.set(true);
    const editing = target && this.editor()?.edit;
    const request = editing ? this.api.editComment(video.id, target.id, input.value.trim()) :
      this.api.addComment(video.id, input.value.trim(), target?.id);
    request.pipe(switchMap(() => this.api.comments(video.id)), takeUntilDestroyed(this.destroy)).subscribe({
      next: comments => {
        if (this.video()?.id !== video.id) return;
        this.comments.set(comments); this.editor.set(null); input.reset(); this.posting.set(false);
        this.feedback.show(editing ? 'Comment updated.' : target ? 'Reply posted.' : 'Comment posted.');
      },
      error: error => {
        if (this.video()?.id !== video.id) return;
        const validation = error.error?.errors?.Text ?? error.error?.errors?.text;
        if (validation?.length) input.setErrors({ server: validation.join(' ') });
        else this.feedback.show(errorMessage(error));
        this.posting.set(false);
      }
    });
  }

  async remove(video: Video, comment: VideoComment) {
    if (!await this.feedback.confirm('Delete comment?', 'This will permanently remove your comment.', 'Delete comment')) return;
    this.api.deleteComment(video.id, comment.id).pipe(switchMap(() => this.api.comments(video.id)), takeUntilDestroyed(this.destroy)).subscribe({
      next: comments => { if (this.video()?.id === video.id) this.comments.set(comments); this.feedback.show('Comment deleted.'); },
      error: error => this.feedback.show(errorMessage(error))
    });
  }
}



