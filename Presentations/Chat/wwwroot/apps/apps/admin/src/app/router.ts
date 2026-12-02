import { type RouteRecordRaw, type Router, createRouter, createWebHistory } from 'vue-router';

const conversationPage = () => import('./features/conversation/AdminConversationPage.vue');
const monitorPage = () => import('./features/monitor/MonitorPage.vue');

/** Route admin (PROMPT 11): /inbox /monitor /flags /broadcasts /templates — dưới base `/admin/` (ADR-0020). */
export const ADMIN_ROUTES: RouteRecordRaw[] = [
  { path: '/', redirect: '/inbox' },
  {
    path: '/inbox',
    component: () => import('./features/inbox/AdminInboxPage.vue'),
    children: [{ path: ':id', name: 'inbox-conversation', component: conversationPage, props: true }],
  },
  {
    path: '/monitor',
    component: monitorPage,
    props: { flagged: false },
    children: [
      {
        path: ':id',
        name: 'monitor-conversation',
        component: conversationPage,
        props: (r) => ({ id: String(r.params['id']), readOnly: true }),
      },
    ],
  },
  {
    path: '/flags',
    // "Bị gắn cờ" = màn giám sát lọc sẵn hội thoại có tin bị gắn cờ.
    component: monitorPage,
    props: { flagged: true },
    children: [
      {
        path: ':id',
        name: 'flags-conversation',
        component: conversationPage,
        props: (r) => ({ id: String(r.params['id']), readOnly: true }),
      },
    ],
  },
  { path: '/broadcasts', component: () => import('./features/broadcasts/BroadcastsPage.vue') },
  { path: '/templates', component: () => import('./features/templates/TemplatesPage.vue') },
  { path: '/reports', component: () => import('./features/reports/ReportsPage.vue') },
  { path: '/:pathMatch(.*)*', redirect: '/inbox' },
];

export function createAdminRouter(): Router {
  return createRouter({ history: createWebHistory('/admin/'), routes: ADMIN_ROUTES });
}
