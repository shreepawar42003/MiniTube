import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { switchMap } from 'rxjs';
import { Api, errorMessage } from './api';
import { FieldError, Icon, mapFields } from './ui';

@Component({
  imports: [ReactiveFormsModule, RouterLink, FieldError, Icon],
  template: `
    <section class="form-panel account">
      <span class="brand-mark"><mt-icon name="play_arrow" /></span>
      <h1>{{ signup ? 'Create an account' : 'Sign in' }}</h1>
      <form [formGroup]="form" (ngSubmit)="submit()">
        @if (signup) {
          <label>Username<input formControlName="username" autocomplete="username" maxlength="50">
            <mt-field-error [control]="form.controls.username" label="Username" />
          </label>
        }
        <label>Email<input type="email" formControlName="email" autocomplete="email" maxlength="254">
          <mt-field-error [control]="form.controls.email" label="Email" />
        </label>
        <label>Password
          <span class="password-control"><input [type]="visible() ? 'text' : 'password'" formControlName="password"
            [autocomplete]="signup ? 'new-password' : 'current-password'" maxlength="100">
            <button class="icon-button" type="button" [attr.aria-label]="visible() ? 'Hide password' : 'Show password'"
              [attr.aria-pressed]="visible()" (click)="visible.set(!visible())"><mt-icon [name]="visible() ? 'visibility_off' : 'visibility'" /></button>
          </span>
          @if (signup) { <small>Use at least 8 characters.</small> }
          <mt-field-error [control]="form.controls.password" label="Password" />
        </label>
        @if (signup) {
          <label>Confirm password<input [type]="visible() ? 'text' : 'password'" formControlName="confirm" autocomplete="new-password" maxlength="100">
            <mt-field-error [control]="form.controls.confirm" label="Confirm password" />
          </label>
        }
        @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
        <button class="button primary" [disabled]="busy()">{{ busy() ? 'Please wait…' : signup ? 'Create account' : 'Sign in' }}</button>
      </form>
      <p class="muted">{{ signup ? 'Already have an account?' : 'New to MiniTube?' }}
        <a [routerLink]="signup ? '/login' : '/signup'" queryParamsHandling="preserve">{{ signup ? 'Sign in' : 'Create an account' }}</a>
      </p>
    </section>`
})
export class Account {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroy = inject(DestroyRef);
  private readonly fb = inject(FormBuilder).nonNullable;
  readonly signup = this.route.snapshot.routeConfig?.path === 'signup';
  readonly error = signal('');
  readonly visible = signal(false);
  readonly busy = signal(false);
  readonly form = this.fb.group({
    username: ['', this.signup ? [Validators.required, Validators.minLength(3), Validators.maxLength(50)] : []],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(254)]],
    password: ['', [Validators.required, Validators.minLength(this.signup ? 8 : 1), Validators.maxLength(100)]],
    confirm: ['', this.signup ? Validators.required : []]
  });

  submit() {
    if (this.busy()) return;
    this.form.markAllAsTouched();
    const { username, email, password, confirm } = this.form.getRawValue();
    if (this.signup) {
      if (username && username.trim().length < 3)
        this.form.controls.username.setErrors({ minlength: { requiredLength: 3 } });
      if (confirm && confirm !== password) this.form.controls.confirm.setErrors({ mismatch: true });
      else if (this.form.controls.confirm.hasError('mismatch')) this.form.controls.confirm.updateValueAndValidity();
    }
    if (this.form.invalid) return;
    this.busy.set(true);
    this.error.set('');
    const request = this.signup
      ? this.api.http.post('/api/users', { username: username.trim(), email: email.trim(), password })
          .pipe(switchMap(() => this.api.login(email.trim(), password)))
      : this.api.login(email.trim(), password);
    request.pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: () => {
        const next = this.route.snapshot.queryParamMap.get('next') ?? '/';
        void this.router.navigateByUrl(/^\/(?:upload|studio(?:\/[^/?#]+)*|watch\/\d+|channel\/new|subscriptions|liked|history|settings|@[a-z0-9_]+)$/.test(next) ? next : '/');
      },
      error: error => {
        if (this.signup && error.status === 409) this.form.controls.email.setErrors({ server: 'An account with this email already exists.' });
        else if (!mapFields(this.form, error.error?.errors)) this.error.set(errorMessage(error));
        this.busy.set(false);
      }
    });
  }
}


