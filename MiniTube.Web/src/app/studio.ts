import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpEventType } from '@angular/common/http';
import { FormBuilder, FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { Api, UploadLimits, Video, errorMessage } from './api';
import { Platform, StudioComment, Summary, activityMessage, categories } from './platform';
import { AgoPipe, Feedback, FieldError, Icon, mapFields } from './ui';

@Component({
  selector: 'mt-studio-nav', imports: [RouterLink, RouterLinkActive, Icon],
  template: `
    <nav class="section-tabs studio-tabs" aria-label="Creator Studio">
      <a routerLink="/studio" routerLinkActive="active" [routerLinkActiveOptions]="{exact:true}"><mt-icon name="dashboard" /> Overview</a>
      <a routerLink="/studio/content" routerLinkActive="active"><mt-icon name="video_library" /> Content</a>
      <a routerLink="/studio/comments" routerLinkActive="active"><mt-icon name="forum" /> Comments</a>
      <a routerLink="/studio/customization" routerLinkActive="active"><mt-icon name="tune" /> Customization</a>
    </nav>`
})
export class StudioNav {}

@Component({
  imports: [RouterLink, DatePipe, DecimalPipe, AgoPipe, ReactiveFormsModule, FieldError, Icon, StudioNav],
  template: `
    <section class="page studio-page">
      <div class="section-heading">
        <div><p class="eyebrow">Creator Studio</p><h1>{{ title }}</h1></div>
        <a class="button primary" routerLink="/upload"><mt-icon name="upload" /> Upload video</a>
      </div>
      <mt-studio-nav />
      @if (loading()) { <p role="status" class="status">Loading Studio…</p> }
      @if (error()) { <div class="error" role="alert">{{ error() }} <button class="link-button" (click)="load()">Retry</button></div> }
      @if (!loading() && !error()) {
        @if (mode === 'overview' && summary(); as data) {
          @if (!platform.channel()) {
            <div class="studio-panel"><h2>Create your channel</h2><p class="muted">Give your videos a public home.</p>
              <a class="button secondary" routerLink="/channel/new">Create channel</a></div>
          }
          <dl class="metrics">
            <div><dt>Subscribers</dt><dd>{{ data.subscribers | number }}</dd></div>
            <div><dt>Videos</dt><dd>{{ data.videos | number }}</dd></div>
            <div><dt>Views</dt><dd>{{ data.views | number }}</dd></div>
            <div><dt>Likes</dt><dd>{{ data.likes | number }}</dd></div>
            <div><dt>Comments</dt><dd>{{ data.comments | number }}</dd></div>
          </dl>
          <div class="studio-panels">
            <section class="studio-panel"><h2>Recent uploads</h2>
              @for (video of data.recent; track video.id) {
                <a class="studio-video" [routerLink]="['/watch', video.id]">{{ video.title }}<small>{{ video.createdAtUtc | ago }}</small></a>
              } @empty { <p class="muted">Your uploaded videos will appear here.</p> }
              <a class="link-button" routerLink="/studio/content">Manage content</a>
            </section>
            <section class="studio-panel"><h2>Top videos</h2>
              @for (video of data.top; track video.id) {
                <a class="studio-video" [routerLink]="['/watch', video.id]">{{ video.title }}<small>{{ video.viewCount | number }} views</small></a>
              } @empty { <p class="muted">No videos to rank yet.</p> }
            </section>
            <section class="studio-panel"><h2>Recent comments</h2>
              @for (comment of data.recentComments; track comment.id) {
                <a class="studio-video" [routerLink]="['/watch', comment.videoId]" [fragment]="'comment-' + comment.id">
                  {{ comment.username }}<small>{{ comment.text }}</small>
                </a>
              } @empty { <p class="muted">No comments on your videos yet.</p> }
              <a class="link-button" routerLink="/studio/comments">Manage comments</a>
            </section>
            <section class="studio-panel"><h2>Channel activity</h2>
              @for (item of data.activity; track item.id) {
                <p class="studio-video">{{ activityMessage(item) }}<small>{{ item.createdAtUtc | ago }}</small></p>
              } @empty { <p class="muted">New subscriber and engagement activity appears here.</p> }
            </section>
          </div>
        }
        @if (mode === 'content') {
          @if (videos().length) {
            <div class="table-scroll">
              <table>
                <thead><tr><th>Video</th><th>Visibility</th><th>Uploaded</th><th>Views</th><th>Likes</th><th>Comments</th><th>Actions</th></tr></thead>
                <tbody>
                  @for (video of videos(); track video.id) {
                    <tr><td><a class="table-video" [routerLink]="['/watch', video.id]">
                      @if (video.thumbnailUrl) { <img [src]="video.thumbnailUrl" alt=""> } @else { <mt-icon name="play_circle" /> }
                      {{ video.title }}</a></td>
                      <td>{{ video.isPrivate ? 'Private' : 'Public' }}</td><td>{{ video.createdAtUtc | date:'mediumDate' }}</td>
                      <td>{{ video.viewCount | number }}</td><td>{{ video.likeCount | number }}</td><td>{{ video.commentCount | number }}</td>
                      <td><div class="row-actions">
                        <a class="icon-button" [routerLink]="['/studio', video.id, 'edit']" aria-label="Edit video" title="Edit video"><mt-icon name="edit" /></a>
                        <button class="icon-button" type="button" (click)="remove(video)" [disabled]="working()" aria-label="Delete video" title="Delete video"><mt-icon name="delete" /></button>
                      </div></td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          } @else { <div class="empty"><mt-icon name="video_library" /><h2>No videos yet</h2><a class="button secondary" routerLink="/upload">Upload a video</a></div> }
        }
        @if (mode === 'comments') {
          @for (comment of comments(); track comment.id) {
            <article class="studio-comment">
              <strong>{{ comment.username }}</strong> <span class="muted">{{ comment.createdAtUtc | ago }}</span>
              <p>{{ comment.text }}</p>
              <div class="row-actions">
                <a class="link-button" [routerLink]="['/watch', comment.videoId]" [fragment]="'comment-' + comment.id">{{ comment.videoTitle }}</a>
                <button class="link-button" (click)="startReply(comment.id)">Reply</button>
              </div>
              @if (replying() === comment.id) {
                <form class="reply-form" (submit)="$event.preventDefault(); reply(comment)">
                  <label>Reply<textarea [formControl]="replyText" rows="2" maxlength="1000"></textarea><mt-field-error [control]="replyText" label="Reply" /></label>
                  <div class="row-actions"><button class="button primary" [disabled]="working()">Post reply</button>
                    <button class="button secondary" type="button" (click)="replying.set(null)">Cancel</button></div>
                </form>
              }
            </article>
          } @empty { <div class="empty"><mt-icon name="forum" /><h2>No comments yet</h2></div> }
        }
      }
    </section>`
})
export class Studio {
  readonly platform = inject(Platform);
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  private readonly feedback = inject(Feedback);
  private readonly destroy = inject(DestroyRef);
  readonly mode = this.route.snapshot.data['mode'] ?? 'overview';
  readonly title = this.mode === 'content' ? 'Channel content' : this.mode === 'comments' ? 'Channel comments' : 'Channel overview';
  readonly videos = signal<Video[]>([]);
  readonly comments = signal<StudioComment[]>([]);
  readonly summary = signal<Summary | null>(null);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly working = signal(false);
  readonly replying = signal<number | null>(null);
  readonly replyText = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(1000)] });
  readonly activityMessage = activityMessage;

  constructor() { this.load(); }

  load() {
    this.loading.set(true);
    this.error.set('');
    forkJoin({
      videos: this.mode === 'content' ? this.api.mine() : of([]),
      comments: this.mode === 'comments' ? this.platform.studioComments() : of([]),
      summary: this.mode === 'overview' ? this.platform.summary() : of(null)
    }).pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: ({ videos, comments, summary }) => {
        this.videos.set(videos); this.comments.set(comments); this.summary.set(summary); this.loading.set(false);
      },
      error: error => { this.error.set(errorMessage(error)); this.loading.set(false); }
    });
  }

  async remove(video: Video) {
    if (this.working() || !await this.feedback.confirm('Delete video?', '“' + video.title + '” will be permanently removed.', 'Delete video')) return;
    this.working.set(true);
    this.api.remove(video.id).pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: () => { this.videos.update(list => list.filter(item => item.id !== video.id)); this.feedback.show('Video deleted.'); this.working.set(false); },
      error: error => { this.feedback.show(errorMessage(error)); this.working.set(false); }
    });
  }

  startReply(id: number) { this.replyText.reset(); this.replying.set(id); }
  reply(comment: StudioComment) {
    this.replyText.markAsTouched();
    if (!this.replyText.value.trim()) this.replyText.setErrors({ required: true });
    if (this.replyText.invalid || this.working()) return;
    this.working.set(true);
    this.api.addComment(comment.videoId, this.replyText.value.trim(), comment.id).pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: () => { this.replying.set(null); this.working.set(false); this.feedback.show('Reply posted.'); },
      error: error => { this.feedback.show(errorMessage(error)); this.working.set(false); }
    });
  }
}

@Component({
  imports: [ReactiveFormsModule, RouterLink, Icon, FieldError],
  template: `
    <section class="form-panel upload-panel">
      <h1>{{ editing ? 'Edit video' : 'Upload video' }}</h1>
      @if (loading()) { <p role="status">Loading…</p> }
      @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
      @if (needsChannel()) {
        <p>Create a channel to publish a video.</p><a class="button primary" routerLink="/channel/new" [queryParams]="{next: '/upload'}">Create channel</a>
      } @else if (limits() && !loading() && !blocked()) {
        <form [formGroup]="form" (ngSubmit)="submit()">
          @if (!editing) {
            <label class="drop-zone" [class.dragging]="dragging()" (dragover)="drag($event)" (dragleave)="dragging.set(false)" (drop)="drop($event)">
              <mt-icon name="upload_file" /><strong>Drop an MP4 here or choose a file</strong>
              <small>MP4 up to {{ limits()!.videoMaxBytes / 1048576 }} MiB</small>
              <input type="file" accept=".mp4,video/mp4" (change)="choose($event, true)" [disabled]="busy()">
              <mt-field-error [control]="form.controls.video" label="Video file" />
            </label>
            @if (videoPreview()) { <video [src]="videoPreview()" controls playsinline class="preview" preload="metadata" (loadedmetadata)="metadata($event)"></video> }
          }
          <label>Title<input formControlName="title" maxlength="150"><small>{{ form.controls.title.value.length }}/150</small>
            <mt-field-error [control]="form.controls.title" label="Title" />
          </label>
          <label>Description<textarea formControlName="description" maxlength="2000" rows="4"></textarea>
            <small>{{ form.controls.description.value.length }}/2000</small><mt-field-error [control]="form.controls.description" label="Description" />
          </label>
          <div class="form-row">
            <label>Category<select formControlName="category">@for (category of categories; track category) { <option>{{ category }}</option> }</select></label>
            <label>Visibility<select formControlName="visibility"><option value="public">Public</option><option value="private">Private</option></select>
              <small>{{ form.controls.visibility.value === 'private' ? 'Only you can watch.' : 'Anyone can discover and watch.' }}</small>
            </label>
          </div>
          <label>{{ editing ? 'Replace thumbnail' : 'Thumbnail' }}
            <small>JPEG, PNG or WebP up to {{ limits()!.thumbnailMaxBytes / 1048576 }} MiB</small>
            <input type="file" accept=".jpg,.jpeg,.png,.webp" (change)="choose($event, false)" [disabled]="busy()">
            <mt-field-error [control]="form.controls.thumbnail" label="Thumbnail" />
          </label>
          @if (thumbnailPreview()) { <img [src]="thumbnailPreview()" alt="Thumbnail preview" class="preview"> }
          @if (busy()) {
            <label>{{ progress() === 100 ? 'Saving…' : 'Uploading · ' + progress() + '%' }}<progress [value]="progress()" max="100"></progress></label>
          }
          <div class="row-actions">
            <button class="button primary" [disabled]="busy()">{{ editing ? 'Save changes' : 'Publish video' }}</button>
            <a class="button secondary" [routerLink]="editing ? '/studio/content' : '/'">{{ busy() ? 'Leave page' : 'Cancel' }}</a>
          </div>
        </form>
      }
    </section>`
})
export class Editor {
  private readonly api = inject(Api);
  private readonly platform = inject(Platform);
  private readonly router = inject(Router);
  private readonly destroy = inject(DestroyRef);
  private readonly feedback = inject(Feedback);
  private readonly fb = inject(FormBuilder).nonNullable;
  readonly id = Number(inject(ActivatedRoute).snapshot.paramMap.get('id'));
  readonly editing = !!this.id;
  readonly categories = categories;
  readonly loading = signal(true);
  readonly needsChannel = signal(false);
  readonly blocked = signal(false);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly dragging = signal(false);
  readonly progress = signal(0);
  readonly limits = signal<UploadLimits | null>(null);
  readonly videoPreview = signal('');
  readonly thumbnailPreview = signal('');
  private duration: number | null = null;
  readonly form = this.fb.group({
    title: ['', [Validators.required, Validators.minLength(3), Validators.maxLength(150)]],
    description: ['', Validators.maxLength(2000)], category: ['Other'], visibility: ['public'],
    video: new FormControl<File | null>(null, this.editing ? [] : Validators.required),
    thumbnail: new FormControl<File | null>(null, this.editing ? [] : Validators.required)
  });

  constructor() {
    this.destroy.onDestroy(() => { URL.revokeObjectURL(this.videoPreview()); URL.revokeObjectURL(this.thumbnailPreview()); });
    forkJoin({ limits: this.api.limits(), own: this.editing ? of(null) : this.platform.own(),
      video: this.editing ? this.api.video(this.id) : of(null)
    }).pipe(takeUntilDestroyed()).subscribe({
      next: ({ limits, own, video }) => {
        this.limits.set(limits);
        this.needsChannel.set(!this.editing && !own);
        if (video && video.userId !== this.api.session()?.user.id) {
          this.error.set('Only the owner can edit this video.');
          this.blocked.set(true);
        } else if (video) {
          this.form.patchValue({ title: video.title, description: video.description, category: video.category,
            visibility: video.isPrivate ? 'private' : 'public' });
          this.thumbnailPreview.set(video.thumbnailUrl ?? '');
        }
        this.loading.set(false);
      },
      error: error => { this.error.set(errorMessage(error)); this.loading.set(false); }
    });
  }

  drag(event: DragEvent) { event.preventDefault(); if (!this.busy()) this.dragging.set(true); }
  drop(event: DragEvent) {
    event.preventDefault(); this.dragging.set(false);
    if (!this.busy()) this.select(event.dataTransfer?.files[0], true);
  }
  choose(event: Event, video: boolean) {
    const input = event.target as HTMLInputElement;
    if (!this.select(input.files?.[0], video)) input.value = '';
  }
  private select(file: File | undefined, video: boolean) {
    const control = video ? this.form.controls.video : this.form.controls.thumbnail;
    const preview = video ? this.videoPreview : this.thumbnailPreview;
    const limits = this.limits()!;
    if (!file) return false;
    const extension = video ? /\.mp4$/i : /\.(jpe?g|png|webp)$/i;
    control.markAsTouched();
    if (!extension.test(file.name) || !file.size || file.size > (video ? limits.videoMaxBytes : limits.thumbnailMaxBytes)) {
      control.setValue(null);
      control.setErrors({ server: video ? 'Choose an MP4 within the displayed size limit.' : 'Choose a JPEG, PNG or WebP within the displayed size limit.' });
      return false;
    }
    URL.revokeObjectURL(preview());
    preview.set(URL.createObjectURL(file));
    control.setValue(file);
    if (video) this.duration = null;
    return true;
  }

  metadata(event: Event) {
    const duration = Math.ceil((event.target as HTMLVideoElement).duration);
    if (Number.isFinite(duration) && duration > 0 && duration <= 86400) this.duration = duration;
  }

  submit() {
    if (this.busy()) return;
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    this.error.set(''); this.progress.set(0); this.busy.set(true);
    const value = this.form.getRawValue();
    const body = new FormData();
    body.set('title', value.title.trim()); body.set('description', value.description.trim());
    body.set('category', value.category); body.set('isPrivate', String(value.visibility === 'private'));
    if (value.video) body.set('video', value.video);
    if (value.thumbnail) body.set('thumbnail', value.thumbnail);
    if (this.duration) body.set('durationSeconds', String(this.duration));
    const url = this.editing ? '/api/videos/' + this.id + '/metadata' : '/api/videos/upload';
    this.api.http.request<Video>(this.editing ? 'PUT' : 'POST', url, { body, observe: 'events', reportProgress: true })
      .pipe(takeUntilDestroyed(this.destroy)).subscribe({
        next: event => {
          if (event.type === HttpEventType.UploadProgress && event.total) this.progress.set(Math.round(event.loaded / event.total * 100));
          if (event.type === HttpEventType.Response) {
            this.feedback.show(this.editing ? 'Changes saved.' : 'Video uploaded.');
            void this.router.navigate(['/watch', this.editing ? this.id : event.body!.id]);
          }
        },
        error: error => {
          if (!mapFields(this.form, error.error?.errors)) this.error.set(errorMessage(error));
          this.busy.set(false);
        }
      });
  }
}


