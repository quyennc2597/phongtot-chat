import { type ApplicationConfig, inject, provideAppInitializer, provideZonelessChangeDetection } from '@angular/core';
import { provideRouter, withComponentInputBinding, withHashLocation } from '@angular/router';
import { ChatSession, TemplateStore, provideChatCore } from '@phongtot/chat-core';
import { CHAT_WEB_ROUTES } from './app.routes';
import { type LaunchOptions } from './core/launch-options';
import { LAUNCH_OPTIONS_TOKEN } from './core/launch-token';

/** Gốc API: cùng origin (dev dùng proxy.conf.json). Đổi khi deploy tách domain. */
const API_BASE_URL = '';
/**
 * Endpoint trả `{ token }` từ phiên đăng nhập phongtot.com (cookie). CHƯA CÓ — cần đội web Phòng Tốt/SSO cung cấp.
 * Trong lúc chờ: trang host cung cấp `window.PhongTotSession.getToken()` (xem BridgeFacade).
 */
const WEB_SESSION_TOKEN_URL: string | null = null;

/**
 * Cấu hình chat-web. HashLocationStrategy + base-href ./ (angular.json) để chạy được trong WebView/mini app.
 * Zoneless: mọi trạng thái là signal.
 */
export function chatWebConfig(launch: LaunchOptions): ApplicationConfig {
  return {
    providers: [
      provideZonelessChangeDetection(),
      provideRouter(CHAT_WEB_ROUTES, withHashLocation(), withComponentInputBinding()),
      provideChatCore({
        apiBaseUrl: API_BASE_URL,
        appKey: launch.appKey,
        embedded: launch.embedded,
        webSessionTokenUrl: WEB_SESSION_TOKEN_URL,
      }),
      { provide: LAUNCH_OPTIONS_TOKEN, useValue: launch },
      provideAppInitializer(() => {
        // Không chặn bootstrap: kết nối hub tự thử lại ở nền.
        void inject(ChatSession).start();
        // Câu hỏi gợi ý + mẫu tin cá nhân (không chặn khởi động).
        void inject(TemplateStore).load();
      }),
    ],
  };
}
