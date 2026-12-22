import { HttpClient, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, tap, throwError } from 'rxjs';

export interface User { id: number; username: string; createdAtUtc: string; }
export interface Video {
  id: number; title: string; description: string; videoUrl: string; thumbnailUrl: string | null;
  channelHandle: string | null; avatarUrl: string | null; subscriberCount: number; commentCount: number;
  isPrivate: boolean; category: string; durationSeconds: number | null;
  userId: number; username: string; createdAtUtc: string; viewCount: number; likeCount: number; liked: boolean;
}
export interface VideoComment { id: number; userId: number; username: string; text: string; createdAtUtc: string; parentId: number | null; avatarUrl: string | null; }
interface Session { token: string; expiresAtUtc: string; user: User; }
export interface UploadLimits { videoMaxBytes: number; thumbnailMaxBytes: number; }

@Injectable({ providedIn: 'root' })
export class Api {
  readonly http = inject(HttpClient);
  readonly session = signal<Session | null>(this.restore());
  private expiryTimer?: ReturnType<typeof setTimeout>;

  constructor() {
    const session = this.session();
    if (session) this.scheduleExpiry(session);
  }

  private restore(): Session | null {
    try {
      const session: Session | null = JSON.parse(sessionStorage.getItem('minitube.session') ?? 'null');
      if (session?.token && session.user && Date.parse(session.expiresAtUtc) > Date.now()) return session;
    } catch { /* A missing or inaccessible session can be recreated by signing in. */ }
    return null;
  }

  private scheduleExpiry(session: Session) {
    clearTimeout(this.expiryTimer);
    this.expiryTimer = setTimeout(() => this.logout(), Math.max(0, Date.parse(session.expiresAtUtc) - Date.now()));
  }

  login(email: string, password: string) {
    return this.http.post<Session>('/api/users/login', { email, password }).pipe(tap(session => {
      this.session.set(session);
      try { sessionStorage.setItem('minitube.session', JSON.stringify(session)); } catch { /* Memory session remains active. */ }
      this.scheduleExpiry(session);
    }));
  }

  logout() {
    if (this.session()) this.http.post('/api/users/logout', null).subscribe({ error: () => {} });
    clearTimeout(this.expiryTimer);
    this.session.set(null);
    try { sessionStorage.removeItem('minitube.session'); } catch { /* Storage is optional. */ }
  }

  videos(search = '', category = '', sort = '') { return this.http.get<Video[]>('/api/videos', { params: { search, category, sort } }); }
  creatorVideos(creator: number, sort = '') { return this.http.get<Video[]>('/api/videos', { params: { creator, sort } }); }
  video(id: number) { return this.http.get<Video>('/api/videos/' + id); }
  user(id: number) { return this.http.get<User>('/api/users/' + id); }
  mine() { return this.http.get<Video[]>('/api/videos/mine'); }
  remove(id: number) { return this.http.delete('/api/videos/' + id); }
  limits() { return this.http.get<UploadLimits>('/api/videos/upload-limits'); }
  comments(id: number) { return this.http.get<VideoComment[]>('/api/videos/' + id + '/comments'); }
  addComment(id: number, text: string, parentId?: number) {
    return this.http.post<VideoComment>('/api/videos/' + id + '/comments', { text, parentId });
  }
  editComment(id: number, comment: number, text: string) {
    return this.http.put('/api/videos/' + id + '/comments/' + comment, { text });
  }
  deleteComment(id: number, comment: number) {
    return this.http.delete('/api/videos/' + id + '/comments/' + comment);
  }
  view(id: number) { return this.http.post('/api/videos/' + id + '/views', null); }
  like(id: number, liked: boolean) {
    const url = '/api/videos/' + id + '/like';
    return liked ? this.http.put(url, null) : this.http.delete(url);
  }
}

export const bearer: HttpInterceptorFn = (request, next) => {
  if (!request.url.startsWith('/api/') || request.url === '/api/users/login' || request.url === '/api/users/logout') return next(request);
  const api = inject(Api);
  const token = api.session()?.token;
  if (!token) return next(request);
  return next(request.clone({ setHeaders: { Authorization: 'Bearer ' + token } })).pipe(
    catchError(error => {
      if (error.status === 401 && api.session()?.token === token) api.logout();
      return throwError(() => error);
    })
  );
};

export const signedIn: CanActivateFn = (_, state) =>
  !!inject(Api).session() || inject(Router).createUrlTree(['/login'], { queryParams: { next: state.url } });

export function errorMessage(error: HttpErrorResponse) {
  if (error.status === 0) return 'MiniTube could not reach the API. Try again in a moment.';
  if (error.status === 413) return 'The selected files exceed the upload limit.';
  if (error.status === 401) return 'Sign in with a valid email and password to continue.';
  if (error.status === 404) return 'This item is unavailable or you do not have permission to change it.';
  if (error.status === 409) return 'This change conflicts with existing information. Review it and try again.';
  const validation = error.error?.errors as Record<string, string[]> | undefined;
  return validation ? Object.values(validation).flat().join(' ') : 'Something went wrong. Try again.';
}

