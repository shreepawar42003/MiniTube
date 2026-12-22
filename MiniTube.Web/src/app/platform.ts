import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Video } from './api';

export interface Channel {
  id: number; ownerId: number; name: string; handle: string; description: string;
  avatarUrl: string | null; bannerUrl: string | null; createdAtUtc: string;
  subscriberCount: number; videoCount: number; subscribed: boolean; notify: boolean;
}
export interface Activity {
  id: number; kind: string; actorName: string; avatarUrl: string | null; handle: string | null;
  videoId: number | null; commentId: number | null; videoTitle: string | null; createdAtUtc: string; read: boolean;
}
export interface StudioComment {
  id: number; videoId: number; videoTitle: string; userId: number; username: string; text: string; createdAtUtc: string;
}
export interface Summary {
  subscribers: number; videos: number; views: number; likes: number; comments: number;
  recent: Video[]; top: Video[]; recentComments: StudioComment[]; activity: Activity[];
}
export const categories = ['Music', 'Gaming', 'Education', 'Technology', 'Entertainment', 'Sports', 'Travel', 'Other'];

@Injectable({ providedIn: 'root' })
export class Platform {
  private readonly http = inject(HttpClient);
  readonly channel = signal<Channel | null>(null);
  readonly subscriptions = signal<Channel[]>([]);
  readonly inbox = signal<{ unread: number; items: Activity[] }>({ unread: 0, items: [] });

  own() { return this.http.get<Channel | null>('/api/channels/mine'); }
  find(handle: string) { return this.http.get<Channel>('/api/channels/' + encodeURIComponent(handle)); }
  search(search: string) { return this.http.get<Channel[]>('/api/channels', { params: { search } }); }
  available(handle: string) { return this.http.get<{ available: boolean }>('/api/channels/available', { params: { handle } }); }
  saveChannel(body: FormData, editing: boolean) {
    return this.http.request<Channel>(editing ? 'PUT' : 'POST', editing ? '/api/channels/mine' : '/api/channels', { body });
  }
  subscribe(channel: Channel) {
    const url = '/api/channels/' + channel.id + '/subscribe';
    return channel.subscribed ? this.http.delete(url) : this.http.put(url, null);
  }
  preference(channel: Channel) {
    return this.http.put('/api/channels/' + channel.id + '/preference', { notify: !channel.notify });
  }
  subscriptionsRequest() { return this.http.get<Channel[]>('/api/subscriptions'); }
  inboxRequest() { return this.http.get<{ unread: number; items: Activity[] }>('/api/notifications'); }
  read(id?: number) { return this.http.put('/api/notifications/' + (id ? id + '/' : '') + 'read', null); }
  library(mode: string) { return this.http.get<Video[]>('/api/videos/library/' + mode); }
  clearHistory(id?: number) { return this.http.delete('/api/history' + (id ? '/' + id : '')); }
  summary() { return this.http.get<Summary>('/api/videos/studio'); }
  studioComments() { return this.http.get<StudioComment[]>('/api/studio/comments'); }
  account() { return this.http.get<{ username: string; email: string; createdAtUtc: string }>('/api/account'); }
}

export function channelRoute(handle: string) { return '/@' + handle; }

export function activityMessage(item: Activity) {
  switch (item.kind) {
    case 'Subscriber': return item.actorName + ' subscribed to your channel.';
    case 'Like': return item.actorName + ' liked ' + item.videoTitle + '.';
    case 'Comment': return item.actorName + ' commented on ' + item.videoTitle + '.';
    case 'Reply': return item.actorName + ' replied to your comment.';
    default: return item.actorName + ' published ' + item.videoTitle + '.';
  }
}
