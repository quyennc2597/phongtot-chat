import { type ApplicationConfig, inject, provideAppInitializer, provideZonelessChangeDetection } from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { ChatSession, provideChatCore } from '@phongtot/chat-core';
import { ADMIN_ROUTES } from './app.routes';
import { AdminStore } from './core/admin.store';

/** Admin = app Angular riêng (Phòng tốt for Work), dùng chung chat-core/chat-ui, X-App-Type = admin. */
export const adminConfig: ApplicationConfig = {
  providers: [
    provideZonelessChangeDetection(),
    provideRouter(ADMIN_ROUTES, withComponentInputBinding()),
    provideChatCore({
      apiBaseUrl: '',
      appKey: 'admin',
      embedded: false,
      // Token lấy từ phiên Phòng Tốt for Work (window.PhongTotSession) — endpoint cookie chưa có, xem handoff.
      webSessionTokenUrl: null,
    }),
    provideAppInitializer(() => {
      void inject(ChatSession).start();
      const admin = inject(AdminStore);
      void admin.loadCounts();
      void admin.loadTemplates();
    }),
  ],
};
