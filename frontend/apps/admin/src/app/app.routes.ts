import { type Routes } from '@angular/router';

/** Route admin (PROMPT 11): /inbox /monitor /flags /broadcasts /templates. */
export const ADMIN_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'inbox' },
  {
    path: 'inbox',
    loadComponent: () => import('./features/inbox/inbox.page').then((m) => m.AdminInboxPage),
    children: [
      { path: ':id', loadComponent: () => import('./features/conversation/admin-conversation.page').then((m) => m.AdminConversationPage) },
    ],
  },
  {
    path: 'monitor',
    loadComponent: () => import('./features/monitor/monitor.page').then((m) => m.MonitorPage),
    data: { flagged: false },
    children: [
      {
        path: ':id',
        loadComponent: () => import('./features/conversation/admin-conversation.page').then((m) => m.AdminConversationPage),
        data: { readOnly: true },
      },
    ],
  },
  {
    path: 'flags',
    // "Bị gắn cờ" = màn giám sát lọc sẵn hội thoại có tin bị gắn cờ.
    loadComponent: () => import('./features/monitor/monitor.page').then((m) => m.MonitorPage),
    data: { flagged: true },
    children: [
      {
        path: ':id',
        loadComponent: () => import('./features/conversation/admin-conversation.page').then((m) => m.AdminConversationPage),
        data: { readOnly: true },
      },
    ],
  },
  { path: 'broadcasts', loadComponent: () => import('./features/broadcasts/broadcasts.page').then((m) => m.BroadcastsPage) },
  { path: 'templates', loadComponent: () => import('./features/templates/templates.page').then((m) => m.TemplatesPage) },
  { path: '**', redirectTo: 'inbox' },
];
