import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { errorMessage } from './api';
import { Platform } from './platform';
import { Appearance, Avatar } from './ui';

@Component({
  imports: [DatePipe, RouterLink, Avatar],
  template: `
    <section class="page settings-page">
      <h1>Account settings</h1>
      @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
      @if (details(); as user) {
        <div class="studio-panel">
          <mt-avatar [src]="platform.channel()?.avatarUrl" [name]="user.username" />
          <dl><dt>Username</dt><dd>{{ user.username }}</dd><dt>Email</dt><dd>{{ user.email }}</dd>
            <dt>Joined</dt><dd>{{ user.createdAtUtc | date:'mediumDate' }}</dd></dl>
          <a class="button secondary" [routerLink]="platform.channel() ? '/studio/customization' : '/channel/new'">
            {{ platform.channel() ? 'Manage channel' : 'Create channel' }}</a>
        </div>
      } @else if (!error()) { <p class="status" role="status">Loading account…</p> }
      <div class="studio-panel appearance-panel">
        <h2>Appearance</h2>
        <label for="theme">Theme</label>
        <select id="theme" [value]="appearance.theme()" (change)="appearance.set($any($event.target).value)">
          <option value="dark">Dark</option><option value="light">Light</option>
        </select>
      </div>
    </section>`
})
export class Settings {
  readonly platform = inject(Platform);
  readonly appearance = inject(Appearance);
  readonly details = signal<{ username: string; email: string; createdAtUtc: string } | null>(null);
  readonly error = signal('');
  constructor() {
    this.platform.account().pipe(takeUntilDestroyed()).subscribe({
      next: details => this.details.set(details), error: error => this.error.set(errorMessage(error))
    });
  }
}

