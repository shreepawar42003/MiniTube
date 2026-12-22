import { Component, Injectable, Pipe, PipeTransform, input, signal } from '@angular/core';
import { AbstractControl } from '@angular/forms';

@Component({ selector: 'mt-icon', template: '<span class="material-symbols-outlined" aria-hidden="true">{{ name() }}</span>' })
export class Icon { readonly name = input.required<string>(); }

@Component({
  selector: 'mt-avatar',
  template: '<span class="avatar">@if (src()) { <img [src]="src()" alt=""> } @else { {{ name().charAt(0).toUpperCase() }} }</span>'
})
export class Avatar { readonly src = input<string | null>(); readonly name = input(''); }

@Pipe({ name: 'ago' })
export class AgoPipe implements PipeTransform {
  transform(value: string): string {
    const timestamp = Date.parse(/(?:Z|[+-]\d\d:\d\d)$/.test(value) ? value : value + 'Z');
    const seconds = Math.max(0, Math.floor((Date.now() - timestamp) / 1000));
    if (seconds < 60) return 'Just now';
    const formatter = new Intl.RelativeTimeFormat(undefined, { numeric: 'always' });
    const units = [['year', 31536000], ['month', 2592000], ['day', 86400], ['hour', 3600], ['minute', 60]] as const;
    for (const [unit, size] of units) if (seconds >= size) return formatter.format(-Math.floor(seconds / size), unit);
    return value;
  }
}

@Pipe({ name: 'duration' })
export class DurationPipe implements PipeTransform {
  transform(seconds: number): string {
    const part = (value: number) => value.toString().padStart(2, '0');
    const hours = Math.floor(seconds / 3600);
    const minutes = Math.floor(seconds / 60) % 60;
    return (hours ? hours + ':' + part(minutes) : minutes) + ':' + part(seconds % 60);
  }
}

@Component({
  selector: 'mt-field-error',
  template: '@if (control().touched && message()) { <small class="field-error" role="alert">{{ message() }}</small> }'
})
export class FieldError {
  readonly control = input.required<AbstractControl>();
  readonly label = input.required<string>();
  message() {
    const errors = this.control().errors;
    if (!errors) return '';
    if (errors['server']) return errors['server'];
    if (errors['required']) return this.label() + ' is required.';
    if (errors['email']) return 'Enter a valid email address.';
    if (errors['minlength']) return this.label() + ' must contain at least ' + errors['minlength'].requiredLength + ' characters.';
    if (errors['maxlength']) return this.label() + ' cannot exceed ' + errors['maxlength'].requiredLength + ' characters.';
    if (errors['pattern']) return 'Use 3–30 letters, numbers or underscores.';
    if (errors['mismatch']) return 'Passwords do not match.';
    return 'Check this value and try again.';
  }
}

export function mapFields(form: AbstractControl, errors?: Record<string, string[]>): boolean {
  let mapped = false;
  for (const [key, messages] of Object.entries(errors ?? {})) {
    const field = key.split('.').at(-1) ?? key;
    const control = form.get(field.charAt(0).toLowerCase() + field.slice(1));
    if (control && messages.length) {
      control.setErrors({ ...control.errors, server: messages.join(' ') });
      control.markAsTouched();
      mapped = true;
    }
  }
  return mapped;
}

interface Confirmation { title: string; message: string; action: string; resolve: (result: boolean) => void; }
@Injectable({ providedIn: 'root' })
export class Feedback {
  readonly toast = signal('');
  readonly confirmation = signal<Confirmation | null>(null);
  private timer?: ReturnType<typeof setTimeout>;
  show(message: string) {
    clearTimeout(this.timer);
    this.toast.set(message);
    this.timer = setTimeout(() => this.toast.set(''), 4800);
  }
  confirm(title: string, message: string, action: string) {
    return new Promise<boolean>(resolve => this.confirmation.set({ title, message, action, resolve }));
  }
  close(result: boolean) {
    this.confirmation()?.resolve(result);
    this.confirmation.set(null);
  }
}

@Injectable({ providedIn: 'root' })
export class Appearance {
  readonly theme = signal(localStorage.getItem('minitube-theme') === 'light' ? 'light' : 'dark');
  constructor() { document.documentElement.dataset['theme'] = this.theme(); }
  set(theme: string) {
    this.theme.set(theme);
    document.documentElement.dataset['theme'] = theme;
    localStorage.setItem('minitube-theme', theme);
  }
}
