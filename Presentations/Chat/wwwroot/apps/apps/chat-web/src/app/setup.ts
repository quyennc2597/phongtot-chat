import { type App } from 'vue';
import { ChatSession, TemplateStore, inject, provide, provideChatCore } from '@phongtot/chat-core';
import { type LaunchOptions } from './core/launch-options';
import { LAUNCH_OPTIONS_TOKEN } from './core/launch-token';
import { createChatWebRouter } from './router';

/** Gốc API: cùng origin (dev dùng proxy của vite). Đổi khi deploy tách domain. */
const API_BASE_URL = '';
/**
 * Endpoint trả `{ token }` từ phiên đăng nhập phongtot.com (cookie). CHƯA CÓ — cần đội web Phòng Tốt/SSO cung cấp.
 * Trong lúc chờ: trang host cung cấp `window.PhongTotSession.getToken()` (xem BridgeFacade).
 */
const WEB_SESSION_TOKEN_URL: string | null = null;

/**
 * Cấu hình chat-web (thay app.config.ts): chat-core + tuỳ chọn khởi động. Gọi TRƯỚC khi tạo app.
 * Router hash (`#/`) + base './' (vite.config) để chạy được trong WebView / mini app.
 */
export function setupChatWeb(launch: LaunchOptions): void {
  provideChatCore({
    apiBaseUrl: API_BASE_URL,
    appKey: launch.appKey,
    embedded: launch.embedded,
    webSessionTokenUrl: WEB_SESSION_TOKEN_URL,
  });
  provide(LAUNCH_OPTIONS_TOKEN, launch);
}

/** Gắn router + chạy phần khởi động nền (thay provideAppInitializer). */
export function installChatWeb(app: App): void {
  app.use(createChatWebRouter());
  // Không chặn khởi động: kết nối hub tự thử lại ở nền.
  void inject(ChatSession).start();
  // Câu hỏi gợi ý + mẫu tin cá nhân (không chặn khởi động).
  void inject(TemplateStore).load();
}
