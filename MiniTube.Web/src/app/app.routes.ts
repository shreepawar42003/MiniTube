import { Routes, UrlSegment } from '@angular/router';
import { signedIn } from './api';
import { Account } from './account';
import { Browse } from './browse';
import { ChannelEditor, ChannelPage } from './channel';
import { Editor, Studio } from './studio';
import { Watch } from './watch';
import { Settings } from './settings';

function publicChannel(segments: UrlSegment[]) {
  if (segments.length !== 1 || !/^@[a-z0-9_]{3,30}$/i.test(segments[0].path)) return null;
  return { consumed: segments, posParams: { handle: new UrlSegment(segments[0].path.slice(1), {}) } };
}

export const routes: Routes = [
  { path: '', component: Browse, title: 'MiniTube', data: { mode: 'home' } },
  { path: 'explore', component: Browse, title: 'Explore · MiniTube', data: { mode: 'explore' } },
  { path: 'search', component: Browse, title: 'Search · MiniTube', data: { mode: 'search' } },
  { path: 'creator/:id', component: Browse, title: 'Creator · MiniTube', data: { mode: 'legacy' } },
  { matcher: publicChannel, component: ChannelPage, title: 'Channel · MiniTube' },
  { path: 'watch/:id', component: Watch, title: 'Watch · MiniTube' },
  { path: 'login', component: Account, title: 'Sign in · MiniTube' },
  { path: 'signup', component: Account, title: 'Create an account · MiniTube' },
  { path: 'channel/new', component: ChannelEditor, canActivate: [signedIn], title: 'Create channel · MiniTube' },
  { path: 'subscriptions', component: Browse, canActivate: [signedIn], title: 'Subscriptions · MiniTube', data: { mode: 'subscriptions' } },
  { path: 'history', component: Browse, canActivate: [signedIn], title: 'History · MiniTube', data: { mode: 'history' } },
  { path: 'liked', component: Browse, canActivate: [signedIn], title: 'Liked videos · MiniTube', data: { mode: 'liked' } },
  { path: 'upload', component: Editor, canActivate: [signedIn], title: 'Upload · MiniTube' },
  { path: 'studio', component: Studio, canActivate: [signedIn], title: 'Creator Studio · MiniTube', data: { mode: 'overview' } },
  { path: 'studio/content', component: Studio, canActivate: [signedIn], title: 'Content · MiniTube', data: { mode: 'content' } },
  { path: 'studio/comments', component: Studio, canActivate: [signedIn], title: 'Comments · MiniTube', data: { mode: 'comments' } },
  { path: 'studio/customization', component: ChannelEditor, canActivate: [signedIn], title: 'Customization · MiniTube', data: { editing: true } },
  { path: 'studio/:id/edit', component: Editor, canActivate: [signedIn], title: 'Edit video · MiniTube' },
  { path: 'settings', component: Settings, canActivate: [signedIn], title: 'Settings · MiniTube' },
  { path: '**', redirectTo: '' }
];
