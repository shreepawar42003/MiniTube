import { Component, ElementRef, effect, inject, signal, viewChild } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { catchError, debounceTime, distinctUntilChanged, filter, forkJoin, of, switchMap, timer } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Api } from './api';
import { Activity, Platform, activityMessage, channelRoute } from './platform';
import { AgoPipe, Appearance, Avatar, Feedback, Icon } from './ui';

@Component({
  selector: 'app-root', imports: [ReactiveFormsModule, RouterLink, RouterLinkActive, RouterOutlet, AgoPipe, Avatar, Icon],
  templateUrl: './app.html'
})
export class App {
  readonly api = inject(Api);
  readonly platform = inject(Platform);
  readonly router = inject(Router);
  readonly appearance = inject(Appearance);
  readonly feedback = inject(Feedback);
  readonly navigation = signal(location.pathname);
  readonly collapsed = signal(matchMedia('(max-width: 1050px)').matches);
  readonly mobileNav = signal(false);
  readonly popup = signal<'profile' | 'notifications' | null>(null);
  readonly search = new FormControl('', { nonNullable: true });
  readonly suggestions = signal<{ title: string; url: string; icon: string }[]>([]);
  readonly searchFocused = signal(false);
  readonly confirmDialog = viewChild<ElementRef<HTMLDialogElement>>('confirmDialog');
  readonly channelRoute = channelRoute;
  readonly activityMessage = activityMessage;

  constructor() {
    this.router.events.pipe(filter(event => event instanceof NavigationEnd), takeUntilDestroyed()).subscribe(() => {
      this.navigation.set(this.router.url);
      this.popup.set(null);
      this.mobileNav.set(false);
      this.searchFocused.set(false);
      const query = this.router.parseUrl(this.router.url).queryParams['q'] ?? '';
      this.search.setValue(query, { emitEvent: false });
    });

    this.search.valueChanges.pipe(debounceTime(260), distinctUntilChanged(), switchMap(query => query.trim().length < 2
      ? of({ channels: [], videos: [] })
      : forkJoin({ channels: this.platform.search(query), videos: this.api.videos(query) }).pipe(
          catchError(() => of({ channels: [], videos: [] })))), takeUntilDestroyed()
    ).subscribe(({ channels, videos }) => this.suggestions.set([
      ...channels.slice(0, 3).map(c => ({ title: c.name + ' · @' + c.handle, url: channelRoute(c.handle), icon: 'person' })),
      ...videos.slice(0, 5).map(v => ({ title: v.title, url: '/watch/' + v.id, icon: 'play_circle' }))
    ]));

    effect(onCleanup => {
      if (!this.api.session()) {
        this.platform.channel.set(null);
        this.platform.subscriptions.set([]);
        this.platform.inbox.set({ unread: 0, items: [] });
        return;
      }
      const initial = forkJoin({ own: this.platform.own(), channels: this.platform.subscriptionsRequest() }).subscribe({
        next: ({ own, channels }) => { this.platform.channel.set(own); this.platform.subscriptions.set(channels); },
        error: () => {}
      });
      const poll = timer(0, 15000).pipe(switchMap(() => this.platform.inboxRequest().pipe(catchError(() => of(null)))))
        .subscribe(inbox => { if (inbox) this.platform.inbox.set(inbox); });
      onCleanup(() => { initial.unsubscribe(); poll.unsubscribe(); });
    });
    effect(() => {
      const dialog = this.confirmDialog()?.nativeElement;
      if (!dialog) return;
      if (this.feedback.confirmation() && !dialog.open) dialog.showModal();
      if (!this.feedback.confirmation() && dialog.open) dialog.close();
    });
  }

  toggleNav() {
    if (matchMedia('(max-width: 680px)').matches) this.mobileNav.update(open => !open);
    else this.collapsed.update(value => !value);
  }

  submitSearch() {
    const q = this.search.value.trim();
    this.searchFocused.set(false);
    void this.router.navigate(q ? ['/search'] : ['/'], { queryParams: q ? { q } : {} });
  }

  togglePopup(type: 'profile' | 'notifications') {
    this.popup.update(current => current === type ? null : type);
    if (this.popup() === 'notifications') this.refreshInbox();
  }

  refreshInbox() {
    this.platform.inboxRequest().subscribe({
      next: inbox => this.platform.inbox.set(inbox),
      error: () => this.feedback.show('Notifications are temporarily unavailable.')
    });
  }

  read(item?: Activity) {
    this.platform.read(item?.id).subscribe({
      next: () => this.refreshInbox(),
      error: () => this.feedback.show('Could not update your notifications.')
    });
    if (item?.videoId) void this.router.navigate(['/watch', item.videoId], { fragment: item.commentId ? 'comment-' + item.commentId : undefined });
    else if (item?.handle) void this.router.navigateByUrl(channelRoute(item.handle));
  }

  logout() {
    this.api.logout();
    this.popup.set(null);
    void this.router.navigate(['/']);
  }
}
