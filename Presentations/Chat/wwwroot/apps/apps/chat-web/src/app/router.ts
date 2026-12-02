import { type RouteRecordRaw, type Router, createRouter, createWebHashHistory } from 'vue-router';

/**
 * Route (hash): `#/` danh sách, `#/c/{conversationId}` hội thoại — khớp CONVERSATION_ROUTE của pt-bridge.
 * Trên desktop InboxPage là khung 3 cột chứa ConversationPage qua <RouterView>.
 */
export const CHAT_WEB_ROUTES: RouteRecordRaw[] = [
  {
    path: '/',
    component: () => import('./features/inbox/InboxPage.vue'),
    children: [
      { path: 'c/:id', name: 'conversation', component: () => import('./features/conversation/ConversationPage.vue'), props: true },
    ],
  },
  // Mẫu tin của tôi (môi giới / chủ nhà): mẫu tin cá nhân + lời chào — ADR-0025.
  { path: '/mau-tin', name: 'my-templates', component: () => import('./features/templates/MyTemplatesPage.vue') },
  { path: '/:pathMatch(.*)*', redirect: '/' },
];

export function createChatWebRouter(): Router {
  return createRouter({ history: createWebHashHistory(), routes: CHAT_WEB_ROUTES });
}
