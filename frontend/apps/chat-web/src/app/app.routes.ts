import { type Routes } from '@angular/router';

/**
 * Route (HashLocation): `#/` danh sách, `#/c/{conversationId}` hội thoại — khớp CONVERSATION_ROUTE của pt-bridge.
 * Trên desktop InboxPage là khung 3 cột chứa ConversationPage qua <router-outlet>.
 */
export const CHAT_WEB_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./features/inbox/inbox.page').then((m) => m.InboxPage),
    children: [{ path: 'c/:id', loadComponent: () => import('./features/conversation/conversation.page').then((m) => m.ConversationPage) }],
  },
  // Mẫu tin của tôi (môi giới / chủ nhà): mẫu tin cá nhân + lời chào — ADR-0025.
  { path: 'mau-tin', loadComponent: () => import('./features/templates/my-templates.page').then((m) => m.MyTemplatesPage) },
  { path: '**', redirectTo: '' },
];
