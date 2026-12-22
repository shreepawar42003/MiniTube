import { DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, debounceTime, distinctUntilChanged, of, switchMap } from 'rxjs';
import { Api, Video, errorMessage } from './api';
import { Grid, Subscribe } from './browse';
import { Channel, Platform, channelRoute } from './platform';
import { Avatar, Feedback, FieldError, Icon, mapFields } from './ui';

@Component({
  imports: [DatePipe, Grid, RouterLink, Avatar, Subscribe, Icon],
  template: `
    <section class="page channel-page">
      @if (loading()) { <p role="status" class="status">Loading channel…</p><div class="skeleton channel-skeleton"></div> }
      @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
      @if (channel(); as data) {
        @if (data.bannerUrl) { <img class="channel-banner" [src]="data.bannerUrl" alt=""> }
        <header class="channel-head">
          <mt-avatar [src]="data.avatarUrl" [name]="data.name" />
          <div>
            <h1>{{ data.name }}</h1>
            <p class="muted">@{{ data.handle }} · {{ subscribers() }} {{ subscribers() === 1 ? 'subscriber' : 'subscribers' }} · {{ data.videoCount }} videos</p>
            @if (data.description) { <p class="channel-blurb">{{ data.description }}</p> }
            <div class="row-actions">
              @if (api.session()?.user?.id === data.ownerId) {
                <a class="button secondary" routerLink="/studio/customization"><mt-icon name="tune" /> Customize channel</a>
                <a class="button secondary" routerLink="/studio/content">Manage videos</a>
              } @else { <mt-subscribe [channel]="data" /> }
            </div>
          </div>
        </header>
        <nav class="section-tabs" aria-label="Channel sections">
          @for (item of tabs; track item) { <button [class.active]="tab() === item" (click)="tab.set(item)">{{ item }}</button> }
        </nav>
        @if (tab() === 'About') {
          <section class="channel-about"><h2>About this channel</h2>
            <p>{{ data.description || 'This channel hasn’t added a description.' }}</p>
            <p class="muted">Joined {{ data.createdAtUtc | date:'mediumDate' }}</p>
          </section>
        } @else {
          <div class="chips" aria-label="Video sort">
            @for (item of sorts; track item.key) {
              <button class="chip" [class.selected]="sort() === item.key" (click)="changeSort(item.key)">{{ item.label }}</button>
            }
          </div>
          @if (videosLoading()) { <p class="status" role="status">Loading videos…</p> }
          @else if (videoError()) { <p class="error" role="alert">{{ videoError() }}</p> }
          @else if (videos().length) { <app-grid [videos]="tab() === 'Home' ? videos().slice(0, 8) : videos()" /> }
          @else { <div class="empty"><mt-icon name="video_library" /><h2>No public videos yet</h2></div> }
        }
      }
    </section>`
})
export class ChannelPage {
  readonly api = inject(Api);
  readonly platform = inject(Platform);
  private readonly route = inject(ActivatedRoute);
  private readonly destroy = inject(DestroyRef);
  readonly channel = signal<Channel | null>(null);
  readonly videos = signal<Video[]>([]);
  readonly loading = signal(true);
  readonly videosLoading = signal(false);
  readonly error = signal('');
  readonly videoError = signal('');
  readonly tabs = ['Home', 'Videos', 'About'];
  readonly tab = signal('Home');
  readonly sorts = [{ key: '', label: 'Latest' }, { key: 'popular', label: 'Popular' }, { key: 'oldest', label: 'Oldest' }];
  readonly sort = signal('');
  private generation = 0;

  constructor() {
    this.route.paramMap.pipe(switchMap(params => {
      this.loading.set(true);
      this.error.set('');
      this.channel.set(null);
      this.sort.set('');
      this.tab.set('Home');
      return this.platform.find(params.get('handle') ?? '').pipe(catchError(error => {
        this.error.set(errorMessage(error));
        return of(null);
      }));
    }), takeUntilDestroyed()).subscribe(channel => {
      this.loading.set(false);
      this.channel.set(channel);
      if (channel) this.changeSort('');
    });
  }

  subscribers() {
    const channel = this.channel();
    if (!channel || !this.api.session()) return channel?.subscriberCount ?? 0;
    const updated = this.platform.subscriptions().find(item => item.id === channel.id);
    if (updated) return updated.subscriberCount;
    return channel.subscriberCount - Number(channel.subscribed);
  }

  changeSort(sort: string) {
    const channel = this.channel();
    if (!channel) return;
    const request = ++this.generation;
    this.sort.set(sort);
    this.videosLoading.set(true);
    this.videoError.set('');
    this.api.creatorVideos(channel.ownerId, sort).pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: videos => { if (request === this.generation) { this.videos.set(videos); this.videosLoading.set(false); } },
      error: error => { if (request === this.generation) { this.videoError.set(errorMessage(error)); this.videosLoading.set(false); } }
    });
  }
}

@Component({
  imports: [ReactiveFormsModule, RouterLink, FieldError],
  template: `
    <section class="form-panel channel-editor">
      <h1>{{ editing ? 'Channel customization' : 'Create your channel' }}</h1>
      <p class="muted">{{ editing ? 'Update what viewers see on your channel.' : 'Choose the name and handle viewers will see.' }}</p>
      @if (loading()) { <p role="status">Loading channel details…</p> }
      @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
      @if (!loading()) {
        <form [formGroup]="form" (ngSubmit)="save()">
          <label>Channel name<input formControlName="name" autocomplete="off" maxlength="80">
            <mt-field-error [control]="form.controls.name" label="Channel name" />
          </label>
          <label>Handle<input formControlName="handle" spellcheck="false" placeholder="@yourchannel" maxlength="31">
            <small>Use 3–30 letters, numbers, or underscores.</small>
            <mt-field-error [control]="form.controls.handle" label="Handle" />
            @if (availability()) { <small role="status">{{ availability() }}</small> }
          </label>
          <label>Description<textarea formControlName="description" rows="4" maxlength="1000"></textarea>
            <small>{{ form.controls.description.value.length }}/1000</small>
            <mt-field-error [control]="form.controls.description" label="Description" />
          </label>
          <label>Profile picture <small>JPEG, PNG, or WebP</small>
            <input type="file" accept=".png,.jpg,.jpeg,.webp" (change)="choose($event, 'avatar')">
            <mt-field-error [control]="form.controls.avatar" label="Profile picture" />
          </label>
          @if (avatarPreview()) { <img class="avatar-preview" [src]="avatarPreview()" alt="Profile picture preview"> }
          <label>Banner <small>JPEG, PNG, or WebP</small>
            <input type="file" accept=".png,.jpg,.jpeg,.webp" (change)="choose($event, 'banner')">
            <mt-field-error [control]="form.controls.banner" label="Banner" />
          </label>
          @if (bannerPreview()) { <img class="banner-preview" [src]="bannerPreview()" alt="Channel banner preview"> }
          <div class="row-actions">
            <button type="submit" class="button primary" [disabled]="saving()">{{ saving() ? 'Saving…' : editing ? 'Save changes' : 'Create channel' }}</button>
            <a class="button secondary" [routerLink]="editing ? '/studio' : '/'">Cancel</a>
          </div>
        </form>
      }
    </section>`
})
export class ChannelEditor {
  private readonly platform = inject(Platform);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroy = inject(DestroyRef);
  private readonly feedback = inject(Feedback);
  private readonly fb = inject(FormBuilder).nonNullable;
  readonly editing = this.route.snapshot.data['editing'] === true;
  readonly error = signal('');
  readonly saving = signal(false);
  readonly loading = signal(true);
  readonly availability = signal('');
  readonly avatarPreview = signal('');
  readonly bannerPreview = signal('');
  private imageLimit = 5 * 1048576;
  readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.minLength(3), Validators.maxLength(80)]],
    handle: ['', [Validators.required, Validators.pattern(/^@?[a-zA-Z0-9_]{3,30}$/)]],
    description: ['', Validators.maxLength(1000)],
    avatar: new FormControl<File | null>(null),
    banner: new FormControl<File | null>(null)
  });

  constructor() {
    inject(Api).limits().pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: limits => this.imageLimit = limits.thumbnailMaxBytes, error: () => {}
    });
    this.platform.own().pipe(takeUntilDestroyed()).subscribe({
      next: channel => {
        if (channel && !this.editing) { void this.router.navigateByUrl(channelRoute(channel.handle)); return; }
        if (!channel && this.editing) { void this.router.navigate(['/channel/new']); return; }
        if (channel) {
          this.form.patchValue({ name: channel.name, handle: '@' + channel.handle, description: channel.description }, { emitEvent: false });
          this.avatarPreview.set(channel.avatarUrl ?? '');
          this.bannerPreview.set(channel.bannerUrl ?? '');
        }
        this.loading.set(false);
      },
      error: error => { this.error.set(errorMessage(error)); this.loading.set(false); }
    });
    const handle = this.form.controls.handle;
    handle.valueChanges.pipe(debounceTime(260), distinctUntilChanged(), switchMap(value => {
      this.availability.set('');
      if (handle.invalid) return of(null);
      return this.platform.available(value).pipe(catchError(() => of(null)));
    }), takeUntilDestroyed()).subscribe(result => {
      if (!result) return;
      if (result.available) this.availability.set('This handle is available.');
      else {
        handle.setErrors({ server: 'This handle is already taken.' });
        handle.markAsTouched();
      }
    });
    this.destroy.onDestroy(() => {
      URL.revokeObjectURL(this.avatarPreview());
      URL.revokeObjectURL(this.bannerPreview());
    });
  }

  choose(event: Event, type: 'avatar' | 'banner') {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;
    const field = this.form.controls[type];
    const preview = type === 'avatar' ? this.avatarPreview : this.bannerPreview;
    field.setValue(null);
    field.markAsTouched();
    if (!/\.(jpe?g|png|webp)$/i.test(file.name) || !file.size || file.size > this.imageLimit) {
      field.setErrors({ server: 'Choose a JPEG, PNG, or WebP up to ' + this.imageLimit / 1048576 + ' MiB.' });
      input.value = '';
      return;
    }
    URL.revokeObjectURL(preview());
    preview.set(URL.createObjectURL(file));
    field.setValue(file);
  }

  save() {
    if (this.saving()) return;
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    this.saving.set(true);
    this.error.set('');
    const { name, handle, description, avatar, banner } = this.form.getRawValue();
    const body = new FormData();
    body.set('name', name.trim()); body.set('handle', handle.trim()); body.set('description', description.trim());
    if (avatar) body.set('avatar', avatar);
    if (banner) body.set('banner', banner);
    this.platform.saveChannel(body, this.editing).pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: channel => {
        this.platform.channel.set(channel);
        this.feedback.show(this.editing ? 'Channel updated.' : 'Channel created.');
        const next = this.route.snapshot.queryParamMap.get('next');
        void this.router.navigateByUrl(!this.editing && next === '/upload' ? '/upload' : channelRoute(channel.handle));
      },
      error: error => {
        if (!mapFields(this.form, error.error?.errors)) this.error.set(errorMessage(error));
        this.saving.set(false);
      }
    });
  }
}

