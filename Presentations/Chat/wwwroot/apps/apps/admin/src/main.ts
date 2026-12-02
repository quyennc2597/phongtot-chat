import { createApp } from 'vue';
import { ChatSession, inject, isDevMode, provideChatCore } from '@phongtot/chat-core';
import { AdminStore } from './app/core/admin.store';
import AdminShell from './app/layout/AdminShell.vue';
import { createAdminRouter } from './app/router';
import './styles.scss';

/**
 * Vào admin: Phòng Tốt for Work đã có phiên (`window.PhongTotSession`) → khởi động luôn; chưa có → cookie phiên / màn đăng nhập.
 * MỌI loại tài khoản đăng nhập được: có quyền quản trị (role Admin / Manager — `Auth:AdminRoles`) → vào admin (nhiều vai trò thì chọn);
 * không có → chuyển sang web chat với vai trò của mình.
 */
async function main(): Promise<void> {
  if (!(window as unknown as { PhongTotSession?: unknown }).PhongTotSession) {
    // Dev + `?as=<userId>`: vào nhanh bằng /dev/token (test E2E). Bản production không có nhánh này.
    if (isDevMode() && new URLSearchParams(window.location.search).has('as')) {
      const { installAdminDevSession } = await import('./dev-session');
      installAdminDevSession();
    } else {
      const { startWebSession } = await import('@phongtot/chat-feature/login');
      await startWebSession({
        here: 'admin',
        subtitle: 'for Work · Quản trị chat',
        devAccounts: isDevMode() ? ['thuha.admin', 'hoanganh', 'quocbao'] : [],
      });
    }
  }
  /** Admin = app riêng (Phòng tốt for Work), dùng chung chat-core/chat-ui, X-App-Type = admin. */
  provideChatCore({
    apiBaseUrl: '',
    appKey: 'admin',
    embedded: false,
    // Token lấy từ phiên Phòng Tốt for Work (window.PhongTotSession) — endpoint cookie chưa có, xem handoff.
    webSessionTokenUrl: null,
  });
  const app = createApp(AdminShell);
  app.use(createAdminRouter());
  void inject(ChatSession).start();
  const admin = inject(AdminStore);
  void admin.loadCounts();
  void admin.loadTemplates();
  app.mount('#app');
}

main().catch((err: unknown) => console.error(err));
